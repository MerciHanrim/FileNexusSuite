namespace FileNexus.Core;

public sealed record ConvertFailure(string Name, string Message);

/// <param name="Lossy">Created files in which characters had to be replaced with "?".</param>
public sealed record ConvertResult(IReadOnlyList<string> Created, IReadOnlyList<ConvertFailure> Failures, IReadOnlyList<string> Lossy);

/// <summary>Converts many files at once. One bad file does not stop the others.</summary>
public static class BatchConverter
{
    /// <summary>Where the result goes: the output folder, or next to the source when none is given.</summary>
    private static string Target(string source, string folder, string extension) =>
        Path.Combine(folder.Length > 0 ? folder : Path.GetDirectoryName(Path.GetFullPath(source))!, Path.GetFileNameWithoutExtension(source) + extension);

    internal static string Numbered(string path, int n) =>
        Path.Combine(Path.GetDirectoryName(path)!, $"{Path.GetFileNameWithoutExtension(path)} ({n}){Path.GetExtension(path)}");

    /// <summary>The path itself, or with a number if a file of that name exists.</summary>
    public static string FreeName(string path)
    {
        var free = path;
        for (int n = 2; File.Exists(free); n++) free = Numbered(path, n);
        return free;
    }

    /// <summary>How many files in the output folder would be replaced.</summary>
    public static int CountExisting(IEnumerable<string> files, string folder, string extension) =>
        files.Select(f => Target(f, folder, extension)).Distinct(StringComparer.OrdinalIgnoreCase).Count(File.Exists);

    /// <param name="meta">A blank title stands for the file name. The encoding is detected for each file.</param>
    /// <param name="overwrite">Otherwise existing files are kept and the new one gets a number.</param>
    public static ConvertResult ToEpub(IReadOnlyList<string> files, string folder, EpubMetadata meta, bool overwrite,
        IProgress<FileProgress>? progress = null, CancellationToken cancel = default) =>
        Run(files, folder, ".epub", overwrite, (source, temp, inFile) =>
        {
            var title = Py.IsBlank(meta.Title) ? Path.GetFileNameWithoutExtension(source) : meta.Title;
            EpubConverter.FromText(source, temp, meta with { Title = title, Encoding = TextEncodings.Detect(source).Name }, inFile);
            return false;
        }, progress, cancel);

    /// <inheritdoc cref="ToEpub"/>
    public static ConvertResult ToText(IReadOnlyList<string> files, string folder, EpubToTextOptions options, string encoding, bool overwrite,
        IProgress<FileProgress>? progress = null, CancellationToken cancel = default) =>
        Run(files, folder, ".txt", overwrite, (source, temp, inFile) =>
        {
            var text = EpubConverter.ToText(source, options, inFile).Text;
            File.WriteAllBytes(temp, TextEncodings.Encode(text.Replace("\n", "\r\n"), encoding));
            return TextEncodings.CheckCompat(text, encoding).Lossy;
        }, progress, cancel);

    private static ConvertResult Run(IReadOnlyList<string> files, string folder, string extension, bool overwrite,
        Func<string, string, IProgress<int>, bool> convert, IProgress<FileProgress>? progress, CancellationToken cancel)
    {
        using var awake = new KeepAwake();
        List<string> created = [], lossy = [];
        var failures = new List<ConvertFailure>();
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var reporter = new FileReporter(files, progress);
        for (int i = 0; i < files.Count; i++)
        {
            cancel.ThrowIfCancellationRequested();
            reporter.Begin(i);
            try
            {
                var wanted = Target(files[i], folder, extension);
                var target = wanted;
                // two sources with the same name must never replace each other
                for (int n = 2; taken.Contains(target) || (!overwrite && File.Exists(target)); n++) target = Numbered(wanted, n);
                bool lost = false;
                SafeFile.Write(target, temp => lost = convert(files[i], temp, reporter));
                taken.Add(target);
                created.Add(target);
                if (lost) lossy.Add(target);
            }
            catch (Exception e) when (e is not (OutOfMemoryException or OperationCanceledException))
            {
                failures.Add(new(Path.GetFileName(files[i]), e.Message));
            }
        }
        reporter.Finish();
        return new(created, failures, lossy);
    }
}
