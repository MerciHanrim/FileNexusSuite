using System.Text;
using FileNexus.Core;

namespace FileNexus.Core.Tests;

public sealed class BulkFixerTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("fns").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    private string Save(string name, string text) => Save(name, Encoding.UTF8.GetBytes(text));

    private string Save(string name, byte[] data)
    {
        var p = Path.Combine(_dir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllBytes(p, data);
        return p;
    }

    private string Folder(string name) => Directory.CreateDirectory(Path.Combine(_dir, name)).FullName;

    private static IReadOnlyList<BulkFile> Run(string[] files, string folder = "", bool keep = false, bool overwrite = true, CancellationToken cancel = default, IProgress<FileProgress>? progress = null) =>
        BulkFixer.Run(files, folder, keep, new(), overwrite, s => s, progress, cancel);

    private static byte[] Damaged(int count) => [.. Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("정상 문장입니다. 오늘은 날씨가 맑습니다.\n", count))), .. Enumerable.Repeat((byte)0xFF, count), .. Encoding.UTF8.GetBytes("\n끝.")];

    [Fact]
    public void Saves_next_to_the_source_with_Windows_line_ends()
    {
        var a = Save("a.txt", "그는 천천히\n걸어갔다.\n\n\n\n끝.");
        var r = Assert.Single(Run([a]));
        Assert.Equal((BulkOutcome.Fixed, Path.Combine(_dir, "[Fixed]a.txt")), (r.Outcome, r.Saved));
        Assert.Equal("그는 천천히 걸어갔다.\r\n\r\n끝.", File.ReadAllText(r.Saved!));
        Assert.Equal("그는 천천히\n걸어갔다.\n\n\n\n끝.", File.ReadAllText(a));
    }

    [Fact]
    public void Files_with_the_same_name_do_not_replace_each_other()
    {
        string[] files = [Save("1/a.txt", "하나."), Save("2/a.txt", "둘.")];
        var saved = Run(files, Folder("out")).Select(r => r.Saved!).ToList();
        Assert.Equal(["[Fixed]a.txt", "[Fixed]a (2).txt"], saved.Select(Path.GetFileName));
        Assert.Equal(["하나.", "둘."], saved.Select(File.ReadAllText));
    }

    [Fact]
    public void Keeps_the_subfolders_below_the_common_folder()
    {
        string[] files = [Save("책/1부/a.txt", "하나."), Save("책/2부/깊이/a.txt", "둘."), Save("책/b.txt", "셋.")];
        var out_ = Folder("out");
        Assert.Equal(["1부/[Fixed]a.txt", "2부/깊이/[Fixed]a.txt", "[Fixed]b.txt"],
            Run(files, out_, keep: true).Select(r => Path.GetRelativePath(out_, r.Saved!).Replace('\\', '/')));
        Assert.Equal(3, BulkFixer.CountExisting(files, out_, true));
        Assert.Equal(1, BulkFixer.CountExisting(files, out_, false));   // only b.txt
    }

    [Fact]
    public void Folder_names_that_only_start_the_same_are_not_common()
    {
        string[] files = [Save("책/a.txt", "하나."), Save("책장/a.txt", "둘.")];
        var out_ = Folder("out");
        Assert.Equal(["책", "책장"], Run(files, out_, keep: true).Select(r => Path.GetRelativePath(out_, Path.GetDirectoryName(r.Saved!)!)));
    }

    [Fact]
    public void Existing_results_are_kept_unless_told_to_overwrite()
    {
        var a = Save("a.txt", "새 글.");
        var old = Save("[Fixed]a.txt", "예전.");
        Assert.EndsWith("[Fixed]a (2).txt", Run([a], overwrite: false)[0].Saved);
        Assert.Equal("예전.", File.ReadAllText(old));
        Assert.Equal(old, Run([a])[0].Saved);
        Assert.Equal("새 글.", File.ReadAllText(old));
    }

    [Fact]
    public void A_file_in_the_list_is_never_replaced()
    {
        string[] files = [Save("a.txt", "하나."), Save("[Fixed]a.txt", "둘.")];
        Assert.Equal(["[Fixed]a (2).txt", "[Fixed][Fixed]a.txt"], Run(files).Select(r => Path.GetFileName(r.Saved!)));
        Assert.Equal("둘.", File.ReadAllText(files[1]));
    }

    [Fact]
    public void Damaged_files_get_a_report_and_hopeless_ones_are_left_alone()
    {
        string[] files = [Save("조금.txt", Damaged(3)), Save("많이.txt", Damaged(5001)), Save("정상.txt", "정상.")];
        var r = Run(files);
        Assert.Equal([BulkOutcome.Damaged, BulkOutcome.Skipped, BulkOutcome.Fixed], r.Select(f => f.Outcome));
        Assert.Equal([3, 5001, 0], r.Select(f => f.Damaged));
        Assert.Contains("���", File.ReadAllText(r[0].Saved!));
        Assert.Contains("Encoding failure count: 3\r\n", File.ReadAllText(r[0].Report!));
        Assert.Null(r[1].Saved);
        Assert.Contains("Skipped (original preserved)", File.ReadAllText(Path.Combine(_dir, "많이.txt.encoding_report.txt")));
        Assert.Null(r[2].Report);
    }

    [Fact]
    public void Reports_of_files_with_the_same_name_do_not_replace_each_other()
    {
        var r = Run([Save("1/a.txt", Damaged(1)), Save("2/a.txt", Damaged(2))], Folder("out"));
        Assert.Equal(["a.txt.encoding_report.txt", "a.txt (2).encoding_report.txt"], r.Select(f => Path.GetFileName(f.Report!)));
        Assert.All(r, f => Assert.True(BulkFixer.IsReport(f.Report!)));
    }

    [Fact]
    public void One_bad_file_does_not_stop_the_others()
    {
        var locked = Save("잠김.txt", "글.");
        using var hold = new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None);
        var r = Run([Path.Combine(_dir, "없음.txt"), locked, Save("a.txt", "글.")]);
        Assert.Equal([BulkOutcome.Failed, BulkOutcome.Failed, BulkOutcome.Fixed], r.Select(f => f.Outcome));
        Assert.All(r.Take(2), f => Assert.False(string.IsNullOrEmpty(f.Error)));
    }

    private sealed class Each(Action<FileProgress> action) : IProgress<FileProgress>
    {
        public void Report(FileProgress value) => action(value);
    }

    [Fact]
    public void Stopping_returns_what_was_done_and_leaves_no_half_files()
    {
        var files = Enumerable.Range(0, 2000).Select(i => Save($"{i}.txt", "글.")).ToArray();
        using var stop = new CancellationTokenSource();
        var r = Run(files, Folder("out"), cancel: stop.Token, progress: new Each(p => { if (p.Done > 0) stop.Cancel(); }));
        Assert.InRange(r.Count, 1, 1999);
        Assert.Equal(r.Count, Directory.GetFiles(Path.Combine(_dir, "out")).Length);
    }
}
