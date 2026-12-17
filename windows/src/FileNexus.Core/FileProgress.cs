namespace FileNexus.Core;

/// <param name="Done">Number of files finished so far.</param>
/// <param name="Name">The file being worked on.</param>
/// <param name="FilePercent">This file alone.</param>
/// <param name="Percent">All files together.</param>
public readonly record struct FileProgress(int Done, string Name, int FilePercent, double Percent);

/// <summary>Turns the progress within each file into the progress of the whole list.</summary>
internal sealed class FileReporter(IReadOnlyList<string> files, IProgress<FileProgress>? progress) : IProgress<int>
{
    private int _index;

    public void Begin(int index)
    {
        _index = index;
        Report(0);
    }

    public void Report(int percent) =>
        progress?.Report(new(_index, Path.GetFileName(files[_index]), percent, (_index + percent / 100.0) * 100 / files.Count));

    public void Finish() => progress?.Report(new(files.Count, "", 100, 100));
}
