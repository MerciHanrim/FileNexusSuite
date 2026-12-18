namespace FileNexus.Core;

public enum WorkflowStep { Fix, Merge, Epub, Tag }

/// <summary>What is done with the files, always in the order of <see cref="WorkflowStep"/>. A step that is not set is left out.</summary>
/// <param name="Name">Name of the merged text and title of the book made from it. Blank: the name of the folder of the first file.</param>
/// <param name="Folder">Empty: save next to the source files.</param>
/// <param name="LastOnly">Otherwise the result of every step is saved.</param>
public sealed record WorkflowPlan(
    LineFixOptions? Fix = null, bool Merge = false, bool Separator = false, EpubMetadata? Epub = null, Func<string, string?>? Tag = null,
    string Name = "", string Folder = "", bool LastOnly = true)
{
    public IReadOnlyList<WorkflowStep> Steps =>
    [
        .. new[] { (WorkflowStep.Fix, Fix != null), (WorkflowStep.Merge, Merge), (WorkflowStep.Epub, Epub != null), (WorkflowStep.Tag, Tag != null) }
            .Where(s => s.Item2).Select(s => s.Item1),
    ];
}

/// <param name="Final">The files of the last step; empty unless every step succeeded.</param>
/// <param name="Saved">Every file written to the output folder, to take them back.</param>
/// <param name="FailedAt">The step that could not deal with a file. Nothing after it was done.</param>
/// <param name="Damaged">Files that were corrected although some of their characters could not be read.</param>
public sealed record WorkflowResult(IReadOnlyList<string> Final, IReadOnlyList<string> Saved, WorkflowStep? FailedAt,
    IReadOnlyList<ConvertFailure> Failures, bool Cancelled, int Damaged);

/// <summary>
/// Runs several functions one after the other, each on the results of the one before. The steps work in a temporary folder,
/// so the source files are only read. The results are handed over at the end, so a run that fails or is stopped leaves nothing behind.
/// </summary>
public static class Workflow
{
    /// <param name="Origin">The source file this one was made from; for a merged text, the first of them.</param>
    private sealed record Item(string Path, string Origin);

    /// <param name="translate">Gives the texts of the encoding reports in the language of the user.</param>
    /// <param name="began">Called with the number of files a step works on, on the thread that does the work.</param>
    /// <param name="ended">Called with the number of files a step has made.</param>
    public static WorkflowResult Run(IReadOnlyList<string> files, WorkflowPlan plan, Func<string, string> translate,
        Action<WorkflowStep, int>? began = null, Action<WorkflowStep, int>? ended = null,
        IProgress<FileProgress>? progress = null, CancellationToken cancel = default)
    {
        using var awake = new KeepAwake();
        var steps = plan.Steps;
        List<string> final = [], saved = [];
        var failures = new List<ConvertFailure>();
        WorkflowStep? failedAt = null;
        bool cancelled = false;
        int damaged = 0;
        if (files.Count == 0 || steps.Count == 0) return new(final, saved, null, failures, false, 0);

        var work = Path.Combine(Path.GetTempPath(), "FileNexusSuite", "workflow-" + Guid.NewGuid().ToString("N")[..12]);
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<Item> items = [.. files.Select(f => new Item(Path.GetFullPath(f), Path.GetFullPath(f)))];
        // what goes to the user, once every step has succeeded: nothing is handed over by a run that fails or is stopped
        List<Item> keep = [], results = [];
        try
        {
            for (int n = 0; n < steps.Count; n++)
            {
                if (cancel.IsCancellationRequested) { cancelled = true; break; }
                var step = steps[n];
                bool last = n == steps.Count - 1;
                var folder = Directory.CreateDirectory(Path.Combine(work, $"{n + 1}")).FullName;
                began?.Invoke(step, items.Count);

                List<Item>? made;
                List<Item> reports = [];
                try
                {
                    made = step switch
                    {
                        WorkflowStep.Fix => Fix(items, folder, plan.Fix!, translate, failures, reports, ref damaged, progress, cancel),
                        WorkflowStep.Merge => Merge(items, folder, plan, failures, progress, cancel),
                        WorkflowStep.Epub => Epub(items, folder, plan, failures, progress, cancel),
                        _ => Tag(items, folder, plan.Tag!, translate, failures),
                    };
                }
                catch (OperationCanceledException) { made = null; }
                // a full disk, a name that is too long: the step ends like one that could not read a file
                catch (Exception e) when (IsIo(e))
                {
                    failures.Add(new(Path.GetFileName(items[0].Origin), e.Message));
                    made = null;
                }
                if (made == null)
                {
                    if (failures.Count > 0) failedAt = step; else cancelled = true;
                    break;
                }
                // a step that was told to stop may hand back less than it was given: nothing of that goes on
                if (cancel.IsCancellationRequested) { cancelled = true; break; }
                items = made;

                // a tag is put on the names of what the step before has made, so that step is not saved under its old names as well
                bool tagFollows = !last && n + 1 == steps.Count - 1 && steps[n + 1] == WorkflowStep.Tag;
                bool kept = !last && !plan.LastOnly && !tagFollows;
                // the reports say where characters were lost, so they are kept whatever becomes of the corrected texts
                keep.AddRange(reports);
                if (last) results = items;
                else if (kept) keep.AddRange(items);
                if (step == WorkflowStep.Fix && !last)
                    try { items = WithoutPrefix(items, copy: kept); }
                    catch (Exception e) when (IsIo(e))
                    {
                        failures.Add(new(Path.GetFileName(items[0].Origin), e.Message));
                        failedAt = step;
                        break;
                    }
                ended?.Invoke(step, items.Count);
            }
            if (failedAt == null && !cancelled && results.Count > 0)
            {
                if (cancel.IsCancellationRequested) cancelled = true;
                else if (!Deliver([.. keep, .. results], plan.Folder, taken, saved, failures)) failedAt = steps[^1];
                else final.AddRange(saved.TakeLast(results.Count));
            }
        }
        finally
        {
            try { if (Directory.Exists(work)) Directory.Delete(work, true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return new(final, saved, failedAt, failures, cancelled, damaged);
    }

    /// <returns>Null when a file could not be corrected, or when the work was stopped.</returns>
    private static List<Item>? Fix(List<Item> items, string folder, LineFixOptions options, Func<string, string> translate, List<ConvertFailure> failures,
        List<Item> reports, ref int damaged, IProgress<FileProgress>? progress, CancellationToken cancel)
    {
        var results = BulkFixer.Run([.. items.Select(i => i.Path)], folder, false, options, true, translate, progress, cancel);
        if (results.Count < items.Count) return null;
        var made = new List<Item>(items.Count);
        for (int i = 0; i < results.Count; i++)
        {
            var f = results[i];
            if (f.Saved == null)
            {
                failures.Add(new(Path.GetFileName(items[i].Origin), f.Error ?? translate(f.Outcome == BulkOutcome.Skipped
                    ? "Skipped (original preserved)" : "Cannot read file with supported encodings")));
                continue;
            }
            if (f.Outcome == BulkOutcome.Damaged) damaged++;
            if (f.Report != null) reports.Add(new(f.Report, items[i].Origin));
            made.Add(new(f.Saved, items[i].Origin));
        }
        return failures.Count > 0 ? null : made;
    }

    /// <summary>The next step reads the names: of the files between the parts, and for the title of a book.</summary>
    /// <param name="copy">The files with the prefix are still needed: they go to the user as they are.</param>
    private static List<Item> WithoutPrefix(List<Item> items, bool copy) =>
    [
        .. items.Select(i =>
        {
            var name = Path.GetFileName(i.Path);
            if (!name.StartsWith(BulkFixer.Prefix, StringComparison.Ordinal) || name.Length == BulkFixer.Prefix.Length + Path.GetExtension(name).Length) return i;
            var plain = Path.Combine(Path.GetDirectoryName(i.Path)!, name[BulkFixer.Prefix.Length..]);
            if (File.Exists(plain)) return i;
            if (copy) File.Copy(i.Path, plain); else File.Move(i.Path, plain);
            return i with { Path = plain };
        }),
    ];

    private static List<Item>? Merge(List<Item> items, string folder, WorkflowPlan plan, List<ConvertFailure> failures, IProgress<FileProgress>? progress, CancellationToken cancel)
    {
        var parts = new List<MergeFile>(items.Count);
        foreach (var i in items)
        {
            cancel.ThrowIfCancellationRequested();
            parts.Add(TextMerger.Inspect(i.Path));
        }
        string text;
        try { text = TextMerger.Merge(parts, plan.Separator, progress, cancel); }
        catch (MergeReadException e)
        {
            failures.Add(new(e.Message.Split('\n')[0], e.InnerException?.Message ?? e.Message));
            return null;
        }
        var path = Path.Combine(folder, FileName(MergedName(plan.Name, items[0].Origin)) + ".txt");
        TextMerger.Save(path, text, "UTF-8");
        return [new(path, items[0].Origin)];
    }

    /// <summary>The name a merged text gets: the one asked for, or that of the folder the first file is in.</summary>
    public static string MergedName(string wanted, string firstFile)
    {
        if (!Py.IsBlank(wanted)) return wanted.Trim();
        var folder = Path.GetFileName(Path.GetDirectoryName(Path.GetFullPath(firstFile)));
        return folder is { Length: > 0 } ? folder : Path.GetFileNameWithoutExtension(firstFile);
    }

    /// <summary>A name Windows accepts for a file.</summary>
    private static string FileName(string name)
    {
        var clean = string.Concat(name.Select(c => Array.IndexOf(Path.GetInvalidFileNameChars(), c) >= 0 ? '_' : c)).Trim().TrimEnd('.');
        return clean.Length > 0 ? clean : "merged";
    }

    private static List<Item>? Epub(List<Item> items, string folder, WorkflowPlan plan, List<ConvertFailure> failures, IProgress<FileProgress>? progress, CancellationToken cancel)
    {
        // a merged text is one book with the name asked for; otherwise every file is a book of its own name
        var meta = plan.Epub! with { Title = plan.Merge ? MergedName(plan.Name, items[0].Origin) : "" };
        var result = BatchConverter.ToEpub([.. items.Select(i => i.Path)], folder, meta, true, progress, cancel);
        failures.AddRange(result.Failures);
        if (result.Failures.Count > 0 || result.Created.Count < items.Count) return null;
        return [.. result.Created.Select((path, i) => new Item(path, items[i].Origin))];
    }

    /// <summary>The files get their new names in the folder of this step. A source file is copied there, never renamed.</summary>
    private static List<Item>? Tag(List<Item> items, string folder, Func<string, string?> rule, Func<string, string> translate, List<ConvertFailure> failures)
    {
        var made = new List<Item>(items.Count);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var i in items)
        {
            var old = Path.GetFileName(i.Path);
            try
            {
                var name = rule(old) ?? old;
                // a colon would write into a stream of another file, a backslash into another folder
                if (!RenameBatch.IsValid(name)) { failures.Add(new(old, translate("Characters not allowed in file names"))); continue; }
                var target = Path.Combine(folder, name);
                for (int n = 2; !used.Add(target); n++) target = BatchConverter.Numbered(Path.Combine(folder, name), n);
                if (i.Path == i.Origin) File.Copy(i.Path, target); else File.Move(i.Path, target);
                made.Add(i with { Path = target });
            }
            catch (Exception e) when (IsIo(e))
            {
                failures.Add(new(old, e.Message));
            }
        }
        return failures.Count > 0 ? null : made;
    }

    /// <summary>Copies the files to where the user wants them. A file that is already there is never replaced: the new one gets a number.</summary>
    private static bool Deliver(List<Item> items, string folder, HashSet<string> taken, List<string> saved, List<ConvertFailure> failures)
    {
        foreach (var i in items)
            try
            {
                var target = Path.Combine(folder.Length > 0 ? folder : Path.GetDirectoryName(i.Origin)!, Path.GetFileName(i.Path));
                var free = target;
                for (int n = 2; taken.Contains(free) || File.Exists(free); n++) free = BatchConverter.Numbered(target, n);
                Directory.CreateDirectory(Path.GetDirectoryName(free)!);
                File.Copy(i.Path, free);
                taken.Add(free);
                saved.Add(free);
            }
            catch (Exception e) when (IsIo(e))
            {
                failures.Add(new(Path.GetFileName(i.Path), e.Message));
                return false;
            }
        return true;
    }

    private static bool IsIo(Exception e) => e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;
}
