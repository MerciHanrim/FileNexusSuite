namespace FileNexus.Core;

/// <summary>A folder with the files or subfolders in it that are to be renamed.</summary>
public sealed record RenameGroup(string Folder, IReadOnlyList<string> Items);

/// <param name="Empty">Chosen folders without anything to rename.</param>
/// <param name="Errors">Folders that could not be read, with the reason.</param>
public sealed record GroupScan(IReadOnlyList<RenameGroup> Groups, IReadOnlyList<string> Empty, IReadOnlyList<string> Errors);

/// <summary>Collects what the Batch Renamer works on, in natural order.</summary>
public static class GroupScanner
{
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
    private static readonly HashSet<string> Ignored = new(Names) { "desktop.ini", "thumbs.db", "thumbs.db:encryptable" };

    /// <summary>The subfolders of each folder, and theirs, each parent folder as one group.</summary>
    /// <param name="known">Folders that are groups already.</param>
    public static GroupScan Folders(IEnumerable<string> parents, IEnumerable<string> known, IProgress<string>? current = null, CancellationToken cancel = default) =>
        Scan(parents, known, cancel, (s, parent) => s.AddFolders(parent, current));

    /// <summary>The files of each folder. A folder without files stands for the folders inside it.</summary>
    /// <param name="known">Folders that are groups already.</param>
    public static GroupScan Files(IEnumerable<string> folders, IEnumerable<string> known, IProgress<string>? current = null, CancellationToken cancel = default) =>
        Scan(folders, known, cancel, (s, folder) => s.AddFiles(folder, current));

    private static GroupScan Scan(IEnumerable<string> folders, IEnumerable<string> known, CancellationToken cancel, Func<State, string, bool> add)
    {
        var state = new State(known.ToHashSet(Names), cancel);
        var empty = new List<string>();
        foreach (var folder in folders.Select(f => Path.TrimEndingDirectorySeparator(Path.GetFullPath(f))).Distinct(Names))
        {
            int errors = state.Errors.Count;
            if (!add(state, folder) && state.Errors.Count == errors) empty.Add(folder);
        }
        return new(state.Groups, empty, state.Errors);
    }

    private sealed class State(HashSet<string> known, CancellationToken cancel)
    {
        public readonly List<RenameGroup> Groups = [];
        public readonly List<string> Errors = [];

        /// <returns>Whether there was something to rename, even if it was in the list already.</returns>
        public bool AddFolders(string parent, IProgress<string>? current)
        {
            cancel.ThrowIfCancellationRequested();
            current?.Report(parent);
            if (Subfolders(parent) is not { Count: > 0 } children) return false;
            if (known.Add(parent)) Groups.Add(new(parent, children));
            foreach (var child in children)
                if (!FileScanner.IsLink(child)) AddFolders(child, current);
            return true;
        }

        public bool AddFiles(string folder, IProgress<string>? current)
        {
            cancel.ThrowIfCancellationRequested();
            current?.Report(folder);
            if (TakeFiles(folder)) return true;
            return Below(folder);

            bool Below(string parent)
            {
                bool any = false;
                foreach (var child in Subfolders(parent) ?? [])
                {
                    cancel.ThrowIfCancellationRequested();
                    if (FileScanner.IsLink(child)) continue;
                    current?.Report(child);
                    any |= TakeFiles(child);
                    any |= Below(child);
                }
                return any;
            }
        }

        private bool TakeFiles(string folder)
        {
            if (Read(folder, Directory.GetFiles) is not { } all) return false;
            var files = all.Where(f => !Ignored.Contains(Path.GetFileName(f))).ToList();
            if (files.Count == 0) return false;
            if (known.Add(folder)) Groups.Add(new(folder, files));
            return true;
        }

        private List<string>? Subfolders(string folder) => Read(folder, Directory.GetDirectories);

        private List<string>? Read(string folder, Func<string, string[]> list)
        {
            try { return [.. list(folder).Where(p => Path.GetFileName(p)[0] != '.' && !IsSystem(p)).OrderBy(p => p, NaturalNameComparer.Instance)]; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Errors.Add(e.Message);
                return null;
            }
        }
    }

    /// <summary>Things like "$RECYCLE.BIN". Folders with an icon of their own are marked as system too, but not hidden.</summary>
    private static bool IsSystem(string path)
    {
        const FileAttributes both = FileAttributes.System | FileAttributes.Hidden;
        try { return (File.GetAttributes(path) & both) == both; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
}
