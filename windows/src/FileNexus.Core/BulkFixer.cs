using System.Diagnostics;
using System.Globalization;

namespace FileNexus.Core;

public enum BulkOutcome { Fixed, Damaged, Skipped, Failed }

/// <param name="Saved">The corrected file, if there is one.</param>
/// <param name="Report">List of the damaged places, if there are any.</param>
/// <param name="Damaged">How many characters could not be read.</param>
/// <param name="Error">Why it failed; null if no encoding fits.</param>
public sealed record BulkFile(string Source, BulkOutcome Outcome, string? Saved = null, string? Report = null, int Damaged = 0, string Encoding = "", string? Error = null);

/// <param name="Percent">All files together.</param>
public readonly record struct BulkProgress(int Done, string Name, double Percent);

/// <summary>Corrects many text files at once. One bad file does not stop the others.</summary>
public static class BulkFixer
{
    public const string Prefix = "[Fixed]", ReportSuffix = ".encoding_report.txt";
    /// <summary>More damage than this means that the encoding was guessed wrong: the file is left alone.</summary>
    private const int MostDamage = 5000, MuchDamage = 500;

    public static bool IsText(string path) => path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase);
    /// <summary>Reports of earlier runs are not picked up when a folder is added.</summary>
    public static bool IsReport(string path) => path.EndsWith(ReportSuffix, StringComparison.OrdinalIgnoreCase);

    /// <summary>The folder that contains all files, or null if they are on different drives.</summary>
    private static string? CommonFolder(IReadOnlyList<string> files)
    {
        string? common = null;
        foreach (var file in files)
        {
            var folder = Path.GetDirectoryName(Path.GetFullPath(file))!;
            common ??= folder;
            while (!IsInside(folder, common))
                if ((common = Path.GetDirectoryName(common)) == null) return null;
        }
        return common;
    }

    private static bool IsInside(string folder, string parent) =>
        folder.StartsWith(parent, StringComparison.OrdinalIgnoreCase)
        && (folder.Length == parent.Length || Path.EndsInDirectorySeparator(parent) || folder[parent.Length] == Path.DirectorySeparatorChar);

    /// <summary>Where each result goes: next to its source, or into the output folder with or without the source's subfolders.</summary>
    private static string[] Targets(IReadOnlyList<string> files, string folder, bool keepFolders)
    {
        var common = folder.Length > 0 && keepFolders ? CommonFolder(files) : null;
        return [.. files.Select(f =>
        {
            var own = Path.GetDirectoryName(Path.GetFullPath(f))!;
            var target = folder.Length == 0 ? own : common == null ? folder : Path.GetFullPath(Path.Combine(folder, Path.GetRelativePath(common, own)));
            return Path.Combine(target, Prefix + Path.GetFileName(f));
        })];
    }

    /// <summary>How many existing files would be replaced.</summary>
    public static int CountExisting(IReadOnlyList<string> files, string folder, bool keepFolders) =>
        Targets(files, folder, keepFolders).Distinct(StringComparer.OrdinalIgnoreCase).Count(File.Exists);

    /// <param name="folder">Empty: save next to each source file.</param>
    /// <param name="overwrite">Otherwise existing files are kept and the new one gets a number.</param>
    /// <param name="translate">Gives the report texts in the language of the user.</param>
    /// <returns>The files dealt with. After a cancellation the rest is missing.</returns>
    public static IReadOnlyList<BulkFile> Run(IReadOnlyList<string> files, string folder, bool keepFolders, LineFixOptions options, bool overwrite,
        Func<string, string> translate, IProgress<BulkProgress>? progress = null, CancellationToken cancel = default)
    {
        using var awake = new KeepAwake();
        var targets = Targets(files, folder, keepFolders);
        var results = new List<BulkFile>(files.Count);
        // neither the results nor the files still to be read may be replaced
        var taken = files.Select(Path.GetFullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var throttle = Stopwatch.StartNew();
        try
        {
            for (int i = 0; i < files.Count; i++)
            {
                var name = Path.GetFileName(files[i]);
                void Tell(int percent)
                {
                    if (i > 0 && throttle.ElapsedMilliseconds < 50) return;
                    progress?.Report(new(i, name, (i + percent / 100.0) * 100 / files.Count));
                    throttle.Restart();
                }
                cancel.ThrowIfCancellationRequested();
                Tell(0);
                results.Add(One(files[i], targets[i], options, overwrite, translate, taken, new Direct(Tell), cancel));
            }
            progress?.Report(new(files.Count, "", 100));
        }
        catch (OperationCanceledException) { }
        return results;
    }

    private sealed class Direct(Action<int> report) : IProgress<int>
    {
        public void Report(int value) => report(value);
    }

    private static BulkFile One(string source, string wanted, LineFixOptions options, bool overwrite,
        Func<string, string> translate, HashSet<string> taken, IProgress<int> progress, CancellationToken cancel)
    {
        try
        {
            using (File.OpenRead(source)) { }   // says why a file cannot be opened
            var read = TextEncodings.ReadSafe(source);
            if (read.Text == null) return new(source, BulkOutcome.Failed);

            bool skip = read.Lossy && read.TotalFailures > MostDamage;
            string? saved = null;
            if (!skip)
            {
                var text = LineFixer.FixBulk(read.Text, options, progress, cancel).Text;
                saved = Free(wanted, taken, keepExisting: !overwrite);
                Directory.CreateDirectory(Path.GetDirectoryName(saved)!);
                TextMerger.Save(saved, text, "UTF-8");
                taken.Add(saved);
            }
            if (!read.Lossy) return new(source, BulkOutcome.Fixed, saved);
            return new(source, skip ? BulkOutcome.Skipped : BulkOutcome.Damaged, saved, WriteReport(source, Path.GetDirectoryName(wanted)!, read, skip, translate, taken),
                read.TotalFailures, read.Encoding);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return new(source, BulkOutcome.Failed, Error: e.Message);
        }
    }

    private static string Free(string wanted, HashSet<string> taken, bool keepExisting)
    {
        var free = wanted;
        for (int n = 2; taken.Contains(free) || (keepExisting && File.Exists(free)); n++) free = BatchConverter.Numbered(wanted, n);
        return free;
    }

    /// <returns>Null if it could not be written; the corrected file is what matters.</returns>
    private static string? WriteReport(string source, string folder, TextReadResult read, bool skipped, Func<string, string> translate, HashSet<string> taken)
    {
        // a report of an earlier run is replaced, one of this run is not
        var wanted = Path.Combine(folder, Path.GetFileName(source) + ReportSuffix);
        var path = wanted;
        for (int n = 2; taken.Contains(path); n++) path = Path.Combine(folder, $"{Path.GetFileName(source)} ({n}){ReportSuffix}");
        try
        {
            Directory.CreateDirectory(folder);
            TextMerger.Save(path, Report(source, read, skipped, translate), "UTF-8");
            taken.Add(path);
            return path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    private static string Report(string source, TextReadResult read, bool skipped, Func<string, string> t)
    {
        static string N(long n) => n.ToString("N0", CultureInfo.InvariantCulture);
        var line = new string('=', 68);
        var rows = new List<string>();
        void Title(string title) => rows.AddRange([line, "  " + t(title), line]);

        Title("File Nexus Suite — Encoding Conversion Report");
        rows.AddRange([
            $"{t("File")}: {Path.GetFileName(source)}",
            $"{t("Path")}: {source}",
            $"{t("File size")}: {N(new FileInfo(source).Length)} bytes",
            $"{t("Detected encoding")}: {read.Encoding.ToUpperInvariant()}",
            $"{t("Encoding failure count")}: {N(read.TotalFailures)}",
            $"{t("Action taken")}: {t(skipped ? "Skipped (original preserved)" : "Corrected")}",
            $"{t("Report generated at")}: {DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}",
            "",
        ]);
        var (place, bytes, context) = (t("Line {line}, Column {col}"), t("Original bytes"), t("Surrounding text"));
        for (int i = 0; i < read.Failures.Count; i++)
        {
            var f = read.Failures[i];
            rows.AddRange([$"[{i + 1}] {place.Replace("{line}", $"{f.Line}").Replace("{col}", $"{f.Column}")}", $"    {bytes}: {f.BadBytesHex}", $"    {context}: \"{f.Context}\"", ""]);
        }
        Title("Summary");
        rows.Add($"{t("Total failures")}: {N(read.TotalFailures)}");
        if (read.TotalFailures > read.Failures.Count)
            rows.Add($"{t("Omitted from tracking (details limited to 5,000 entries)")}: {N(read.TotalFailures - read.Failures.Count)}");
        rows.Add("");
        Title("Recommended action");
        rows.AddRange([t(skipped ? AdviceSkipped : read.TotalFailures > MuchDamage ? AdviceMuchDamage : AdviceDamage), ""]);
        return string.Join('\n', rows);
    }

    private const string AdviceDamage =
        "The file was corrected successfully, but some characters are damaged.\n" +
        "Please review the affected lines in Notepad or a dedicated text editor,\n" +
        "and consider re-downloading from the original source if needed.";
    private const string AdviceMuchDamage =
        "The file was corrected, but many characters are damaged.\n" +
        "The corrected output quality may be degraded — please review it carefully.\n" +
        "Prioritize verifying the integrity of the original file.";
    private const string AdviceSkipped = 
        "This file had more than 5,000 decoding failures with the encoding shown\n" +
        "above (\"Detected encoding\"). This strongly suggests that the file's\n" +
        "actual encoding differs from what was detected. Forcing an incorrect\n" +
        "encoding could damage the output more than the original file, so it has\n" +
        "been automatically excluded to protect the original.\n\n" +
        "Recommended action:\n" +
        "- Review this file individually in Text Fixer.\n" +
        "- Check if the file might be in a different encoding (UTF-8, Shift-JIS, etc.).";
}
