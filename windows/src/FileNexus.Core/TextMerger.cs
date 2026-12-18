namespace FileNexus.Core;

/// <summary>One entry of the Text Merger list. For documents, <see cref="Encoding"/> is the format name.</summary>
public sealed record MergeFile(string Path, string Encoding, double Confidence, int Lines)
{
    public bool IsDocument => TextMerger.DocumentExtensions.Contains(System.IO.Path.GetExtension(Path));
    public string Name => System.IO.Path.GetFileName(Path);
}

/// <param name="LegacyHwp">How many old-format .hwp files were skipped.</param>
public sealed record FolderScan(IReadOnlyList<string> Files, int LegacyHwp);

/// <summary>A file that could not be read while merging.</summary>
public sealed class MergeReadException(string fileName, Exception inner) : Exception($"{fileName}\n{inner.Message}", inner);

public static class TextMerger
{
    public static readonly IReadOnlySet<string> DocumentExtensions =
        new HashSet<string>([".docx", ".pdf", ".xlsx", ".hwpx"], StringComparer.OrdinalIgnoreCase);

    public static readonly IReadOnlySet<string> SupportedExtensions =
        new HashSet<string>([.. DocumentExtensions, ".txt", ".md", ".csv", ".log", ".json", ".xml", ".html", ".py"], StringComparer.OrdinalIgnoreCase);

    // ── Collecting files ─────────────────────────────────────────

    /// <summary>Expands folders recursively and keeps supported files, in a stable order without duplicates.</summary>
    public static FolderScan Scan(IEnumerable<string> paths, IProgress<int>? found = null, CancellationToken cancel = default)
    {
        int hwp = 0;
        var files = FileScanner.Scan(paths, path =>
        {
            var ext = Path.GetExtension(path);
            if (ext.Equals(".hwp", StringComparison.OrdinalIgnoreCase)) hwp++;
            return SupportedExtensions.Contains(ext);
        }, found: found, cancel: cancel);
        return new(files, hwp);
    }

    /// <summary>Detects the encoding and counts the lines of one file.</summary>
    public static MergeFile Inspect(string path)
    {
        var ext = Path.GetExtension(path);
        if (DocumentExtensions.Contains(ext)) return new(path, ext[1..].ToUpperInvariant(), 1.0, 0);
        var enc = TextEncodings.DetectWhole(path);
        int lines = 0;
        try
        {
            var text = TextEncodings.ReadText(path, enc.Name);
            lines = text.AsSpan().Count('\n') + (text.Length > 0 && text[^1] != '\n' ? 1 : 0);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return new(path, enc.Name, enc.Confidence, lines);
    }

    public static string RecommendEncoding(IEnumerable<MergeFile> files) =>
        TextEncodings.RecommendSaveEncoding([.. files.Where(f => !f.IsDocument).Select(f => new DetectedEncoding(f.Encoding, f.Confidence))]);

    // ── Merging ──────────────────────────────────────────────────

    public static string Merge(IReadOnlyList<MergeFile> files, bool separator, IProgress<FileProgress>? progress = null, CancellationToken cancel = default)
    {
        using var awake = new KeepAwake();
        var rule = new string('─', 60);
        var parts = new List<string>(files.Count);
        var reporter = new FileReporter([.. files.Select(f => f.Path)], progress);
        for (int i = 0; i < files.Count; i++)
        {
            cancel.ThrowIfCancellationRequested();
            reporter.Begin(i);
            var f = files[i];
            string text;
            try { text = DocumentReader.Read(f.Path, f.IsDocument ? "utf-8" : f.Encoding); }
            catch (Exception e) when (e is not OutOfMemoryException) { throw new MergeReadException(f.Name, e); }
            parts.Add(separator ? $"{rule}\n▶ {f.Name}\n{rule}\n{text}" : text);
        }
        var merged = string.Join('\n', parts);
        reporter.Finish();
        return merged;
    }

    /// <summary>Save choices as shown in the list, mapped to codec names.</summary>
    public static string Codec(string saveEncoding) => saveEncoding switch
    {
        "UTF-8-BOM" => "utf-8-sig",
        "Shift-JIS" => "shift_jis",
        _ => saveEncoding.ToLowerInvariant(),
    };

    /// <summary>Writes Windows line endings. The target is replaced only after everything has been written.</summary>
    public static void Save(string path, string text, string saveEncoding)
    {
        var data = TextEncodings.Encode(text.Replace("\n", "\r\n"), Codec(saveEncoding));
        SafeFile.Write(path, temp => File.WriteAllBytes(temp, data));
    }
}

/// <summary>Reordering of list rows.</summary>
public static class RowOrder
{
    /// <summary>Moves the rows one step up (-1) or down (+1). Returns null when they are already at the edge.</summary>
    public static List<T>? Step<T>(IReadOnlyList<T> items, IEnumerable<int> rows, int delta)
    {
        var sel = rows.Order().ToList();
        if (sel.Count == 0 || (delta < 0 ? sel[0] == 0 : sel[^1] == items.Count - 1)) return null;
        var list = items.ToList();
        if (delta > 0) sel.Reverse();
        foreach (var r in sel) (list[r], list[r + delta]) = (list[r + delta], list[r]);
        return list;
    }

    /// <summary>Moves the rows together so they start where the row at <paramref name="insertAt"/> was.</summary>
    public static List<T> Move<T>(IReadOnlyList<T> items, IEnumerable<int> rows, int insertAt)
    {
        var sel = rows.ToHashSet();
        var list = items.Where((_, i) => !sel.Contains(i)).ToList();
        list.InsertRange(insertAt - sel.Count(r => r < insertAt), items.Where((_, i) => sel.Contains(i)));
        return list;
    }
}
