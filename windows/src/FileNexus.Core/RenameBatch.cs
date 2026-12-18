using System.Diagnostics;

namespace FileNexus.Core;

public enum SkipReason { SameTarget, TargetExists, InvalidName }

public sealed record RenameSkip(string Path, string NewName, SkipReason Reason);

/// <param name="Renames">What can be renamed without touching anything else.</param>
public sealed record RenamePlan(IReadOnlyList<RenamePair> Renames, IReadOnlyList<RenameSkip> Skipped);

/// <param name="Done">Only what really happened; feed it to <see cref="RenameBatch.Undo"/>.</param>
public sealed record RenameResult(IReadOnlyList<RenamePair> Done, IReadOnlyList<ConvertFailure> Failures);

/// <summary>
/// Plans and carries out renames of files and folders within their parent folders. Nothing existing is ever replaced.
/// Folders may be renamed together with what is inside them: all paths are the ones before the first rename.
/// </summary>
public static class RenameBatch
{
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
    /// <summary>Full path after the rename, as long as no parent folder is renamed too.</summary>
    public static string Target(RenamePair p) => Path.Combine(Path.GetDirectoryName(p.Path)!, p.NewName);

    /// <param name="rule">New name for a file name, or null when it stays as it is.</param>
    public static RenamePlan Plan(IEnumerable<string> files, Func<string, string?> rule) =>
        Plan(files.Select(f => new RenamePair(f, rule(Path.GetFileName(f)) ?? Path.GetFileName(f))));

    public static RenamePlan Plan(IEnumerable<RenamePair> pairs)
    {
        var renames = new List<RenamePair>();
        var skipped = new List<RenameSkip>();
        var targets = new HashSet<string>(Names);
        foreach (var pair in pairs)
        {
            var (path, name) = pair;
            if (name == Path.GetFileName(path)) continue;
            if (!IsValid(name)) skipped.Add(new(path, name, SkipReason.InvalidName));
            else if (!targets.Add(Target(pair))) skipped.Add(new(path, name, SkipReason.SameTarget));
            else renames.Add(pair);
        }

        // A name is free when nothing has it or its owner moves away. Every skipped owner can block another one.
        var moving = renames.Select(p => p.Path).ToHashSet(Names);
        var exists = renames.Where(p => Exists(Target(p))).ToList();
        while (exists.Where(p => moving.Contains(p.Path) && !moving.Contains(Target(p))).ToList() is { Count: > 0 } blocked)
            foreach (var p in blocked)
            {
                moving.Remove(p.Path);
                skipped.Add(new(p.Path, p.NewName, SkipReason.TargetExists));
            }
        return new([.. renames.Where(p => moving.Contains(p.Path))], skipped);
    }

    internal static bool IsValid(string name) =>
        name.Length > 0 && name.AsSpan().IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && name[^1] is not (' ' or '.');

    private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);
    private static int Depth(string path) => path.AsSpan().Count(Path.DirectorySeparatorChar);

    /// <summary>Renames in an order that lets files take over each other's names, also in a circle.</summary>
    /// <param name="cancel">Stops between two renames; the result tells what was done until then.</param>
    public static RenameResult Apply(IReadOnlyList<RenamePair> renames, IProgress<int>? progress = null, CancellationToken cancel = default) =>
        // what is inside a folder first: renaming the folder changes the paths below it
        Run([.. renames.OrderByDescending(p => Depth(p.Path))], progress, cancel);

    /// <summary>Gives everything its old name back.</summary>
    public static RenameResult Undo(IReadOnlyList<RenamePair> done, IProgress<int>? progress = null, CancellationToken cancel = default) =>
        // outer folders first: after that the paths inside are valid again
        Run([.. done.Select(p => new RenamePair(Target(p), Path.GetFileName(p.Path))).OrderBy(p => Depth(p.Path))], progress, cancel);

    /// <summary>The renames that <paramref name="undo"/> did not reverse but could reverse when tried again.</summary>
    public static List<RenamePair> Remaining(IReadOnlyList<RenamePair> done, RenameResult undo)
    {
        var back = undo.Done.Select(p => p.Path).ToHashSet(Names);
        var left = done.Where(p => !back.Contains(Target(p))).ToList();
        return left.Exists(p => Exists(Target(p))) ? left : [];
    }

    /// <summary>Where a path is after <see cref="Apply"/>, following its renamed parent folders.</summary>
    public static Func<string, string> After(RenameResult apply) => Follow(apply.Done, (path, _) => path);

    /// <summary>Where a path is after <see cref="Undo"/>.</summary>
    public static Func<string, string> AfterUndo(RenameResult undo) => Follow(undo.Done, (_, moved) => moved);

    private static Func<string, string> Follow(IReadOnlyList<RenamePair> done, Func<string, string, string> key)
    {
        var names = new Dictionary<string, string>(Names);
        foreach (var p in done) names[p.Path] = p.NewName;
        var known = new Dictionary<string, string>(Names);
        return Find;

        string Find(string path)
        {
            if (known.TryGetValue(path, out var result)) return result;
            if (Path.GetDirectoryName(path) is not { } parent) return path;
            var moved = Path.Combine(Find(parent), Path.GetFileName(path));
            if (names.TryGetValue(key(path, moved), out var name)) moved = Path.Combine(Path.GetDirectoryName(moved)!, name);
            return known[path] = moved;
        }
    }

    private static RenameResult Run(List<RenamePair> renames, IProgress<int>? progress, CancellationToken cancel)
    {
        using var awake = new KeepAwake();
        var patience = new Patience(cancel);
        var waiting = new Dictionary<string, RenamePair>(Names);
        foreach (var p in renames) waiting.TryAdd(p.Path, p);
        var parked = new Dictionary<string, string>(Names);
        var done = new List<RenamePair>();
        var failures = new List<ConvertFailure>();

        foreach (var first in renames)
        {
            if (cancel.IsCancellationRequested) break;
            // whoever owns the wanted name has to go first
            var chain = new Stack<RenamePair>();
            for (RenamePair? next = first; next is { } p && waiting.Remove(p.Path); next = waiting.TryGetValue(Target(p), out var owner) ? owner : null)
                chain.Push(p);
            if (chain.Count > 1 && Names.Equals(Target(chain.Peek()), first.Path))
            {
                var aside = first.Path + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";
                try { Move(first.Path, aside, patience); parked[first.Path] = aside; }
                catch (Exception e) when (IsIo(e)) { }   // the renames below report it
            }
            while (chain.TryPop(out var p))
            {
                var source = parked.GetValueOrDefault(p.Path, p.Path);
                try
                {
                    Move(source, Target(p), patience);
                    done.Add(p);
                }
                catch (Exception e) when (IsIo(e))
                {
                    failures.Add(new(Path.GetFileName(p.Path), e.Message));
                    if (source != p.Path)
                        try { Move(source, p.Path, patience); }
                        catch (Exception x) when (IsIo(x))
                        {
                            // its old name has gone to another file of the circle: it stays under the spare name, and undo brings it back
                            failures.Add(new(Path.GetFileName(source), x.Message));
                            done.Add(new(p.Path, Path.GetFileName(source)));
                        }
                }
                progress?.Report(done.Count + failures.Count);
            }
        }
        return new(done, failures);
    }

    private static void Move(string from, string to, Patience patience)
    {
        if (!Directory.Exists(from)) { File.Move(from, to); return; }
        while (true)
            try { Directory.Move(from, to); return; }
            catch (Exception e) when (IsLocked(e) && patience.Wait()) { }
    }

    /// <summary>Explorer, virus scanners and the like often let go of a folder after a moment.</summary>
    private sealed class Patience(CancellationToken cancel)
    {
        private readonly Stopwatch _used = new();

        /// <summary>Waits a little. False when all the waiting of this batch together took too long.</summary>
        public bool Wait()
        {
            if (_used.ElapsedMilliseconds > 6000 || cancel.IsCancellationRequested) return false;
            _used.Start();
            cancel.WaitHandle.WaitOne(300);
            _used.Stop();
            return true;
        }
    }

    private static bool IsLocked(Exception e) => (uint)e.HResult is 0x80070005 or 0x80070020;
    private static bool IsIo(Exception e) => e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;
}
