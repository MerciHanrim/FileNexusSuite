namespace FileNexus.Core;

public static class FileScanner
{
    /// <summary>Expands folders and keeps the accepted files, in a stable order without duplicates.</summary>
    /// <param name="found">Number of files so far.</param>
    public static List<string> Scan(IEnumerable<string> paths, Func<string, bool> accept, bool recursive = true,
        IProgress<int>? found = null, CancellationToken cancel = default)
    {
        var files = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Take(string path)
        {
            if (accept(path) && seen.Add(path)) files.Add(path);
        }

        void Walk(string folder)
        {
            cancel.ThrowIfCancellationRequested();
            string[] inside, folders;
            try { inside = Directory.GetFiles(folder); folders = recursive ? Directory.GetDirectories(folder) : []; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return; }
            foreach (var f in inside.Order(StringComparer.Ordinal)) Take(f);
            found?.Report(files.Count);
            foreach (var d in folders.Order(StringComparer.Ordinal))
                if (!IsLink(d)) Walk(d);
        }

        foreach (var p in paths)
            if (Directory.Exists(p)) Walk(p);
            else if (File.Exists(p)) Take(p);
        return files;
    }

    /// <summary>Links could lead back to a parent folder. Cloud folders are reparse points too, but not links.</summary>
    internal static bool IsLink(string folder)
    {
        try { return new DirectoryInfo(folder).LinkTarget != null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return true; }
    }
}
