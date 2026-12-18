using System.Text;
using FileNexus.Core;

namespace FileNexus.Core.Tests;

public sealed class WorkflowTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("fns").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    private static readonly EpubToTextOptions Plain = new(KeepTitles: false);

    private string Save(string name, string text)
    {
        var p = Path.Combine(_dir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllBytes(p, Encoding.UTF8.GetBytes(text));
        return p;
    }

    private string Folder(string name) => Directory.CreateDirectory(Path.Combine(_dir, name)).FullName;
    private string[] Chapters() => [Save(@"book\1.txt", "그는 천천히\n걸어갔다."), Save(@"book\2.txt", "문이\n열렸다.")];
    private static string[] Names(string folder) => [.. Directory.GetFiles(folder).Select(Path.GetFileName).Order(StringComparer.Ordinal)!];
    private static WorkflowResult Run(string[] files, WorkflowPlan plan, CancellationToken cancel = default) => Workflow.Run(files, plan, s => s, cancel: cancel);

    [Fact]
    public void Three_steps_leave_one_book_and_the_sources_as_they_were()
    {
        var files = Chapters();
        var r = Run(files, new(Fix: new(), Merge: true, Epub: new(), Name: "겨울 바다", Folder: Folder("out")));
        Assert.Equal((null, false, 0), (r.FailedAt, r.Cancelled, r.Failures.Count));
        var epub = Assert.Single(r.Final);
        Assert.Equal(["겨울 바다.epub"], Names(Folder("out")));
        Assert.Equal(r.Final, r.Saved);
        var text = EpubConverter.ToText(epub, Plain).Text;
        Assert.Contains("그는 천천히 걸어갔다.", text);
        Assert.True(text.IndexOf("걸어갔다", StringComparison.Ordinal) < text.IndexOf("문이 열렸다.", StringComparison.Ordinal));
        Assert.Equal("그는 천천히\n걸어갔다.", File.ReadAllText(files[0]));
        Assert.Equal(["1.txt", "2.txt"], Names(Path.Combine(_dir, "book")));
    }

    [Fact]
    public void The_title_of_the_book_is_the_name_asked_for()
    {
        var r = Run(Chapters(), new(Merge: true, Epub: new(), Name: "겨울 바다", Folder: Folder("out")));
        Assert.Equal("■ 겨울 바다", EpubConverter.ToText(r.Final[0], Plain).Text.Split('\n')[0]);
    }

    [Fact]
    public void Without_a_name_the_folder_of_the_first_file_names_the_result()
    {
        var r = Run(Chapters(), new(Merge: true, Folder: Folder("out")));
        Assert.Equal(["book.txt"], Names(Folder("out")));
        Assert.Equal("그는 천천히\r\n걸어갔다.\r\n문이\r\n열렸다.", File.ReadAllText(r.Final[0]));
    }

    [Fact]
    public void Every_step_can_be_kept()
    {
        var r = Run(Chapters(), new(Fix: new(), Merge: true, Epub: new(), Name: "책", Folder: Folder("out"), LastOnly: false));
        Assert.Equal(["[Fixed]1.txt", "[Fixed]2.txt", "책.epub", "책.txt"], Names(Folder("out")));
        Assert.Equal(4, r.Saved.Count);
        Assert.Equal([Path.Combine(_dir, "out", "책.epub")], r.Final);
    }

    [Fact]
    public void An_empty_folder_means_next_to_the_sources()
    {
        var r = Run(Chapters(), new(Fix: new(), Epub: new()));
        Assert.Equal(["1.epub", "1.txt", "2.epub", "2.txt"], Names(Path.Combine(_dir, "book")));
        Assert.Equal(2, r.Final.Count);
    }

    [Fact]
    public void An_existing_file_is_never_replaced()
    {
        var old = Save(@"out\책.epub", "old");
        var r = Run(Chapters(), new(Merge: true, Epub: new(), Name: "책", Folder: Folder("out")));
        Assert.Equal([Path.Combine(_dir, "out", "책 (2).epub")], r.Final);
        Assert.Equal("old", File.ReadAllText(old));
    }

    [Fact]
    public void A_tag_goes_on_the_name_of_the_last_result_only()
    {
        var r = Run(Chapters(), new(Merge: true, Epub: new(), Tag: n => NameRules.AddTags(n, ["2026"]), Name: "책", Folder: Folder("out"), LastOnly: false));
        Assert.Equal(["[2026] 책.epub", "책.txt"], Names(Folder("out")));
        Assert.Equal([Path.Combine(_dir, "out", "[2026] 책.epub")], r.Final);
    }

    [Fact]
    public void A_file_that_cannot_be_read_stops_everything_and_saves_nothing()
    {
        var files = Chapters().Append(Path.Combine(_dir, "book", "missing.txt")).ToArray();
        var r = Run(files, new(Fix: new(), Merge: true, Epub: new(), Folder: Folder("out"), LastOnly: false));
        Assert.Equal(WorkflowStep.Fix, r.FailedAt);
        Assert.Equal("missing.txt", Assert.Single(r.Failures).Name);
        Assert.Empty(r.Saved);
        Assert.Empty(Names(Folder("out")));
    }

    [Fact]
    public void Steps_are_announced_in_their_order()
    {
        var seen = new List<string>();
        Workflow.Run(Chapters(), new(Fix: new(), Merge: true, Epub: new(), Folder: Folder("out")), s => s,
            (step, n) => seen.Add($"{step} {n}"), (step, n) => seen.Add($"/{step} {n}"));
        Assert.Equal(["Fix 2", "/Fix 2", "Merge 2", "/Merge 1", "Epub 1", "/Epub 1"], seen);
    }

    [Fact]
    public void Stopped_before_the_start_nothing_is_saved()
    {
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        var r = Run(Chapters(), new(Fix: new(), Merge: true, Folder: Folder("out")), cancel.Token);
        Assert.True(r.Cancelled);
        Assert.Empty(r.Saved);
    }

    [Theory]
    [InlineData(WorkflowStep.Fix)]
    [InlineData(WorkflowStep.Merge)]
    [InlineData(WorkflowStep.Epub)]
    public void Stopped_in_the_middle_nothing_is_saved(WorkflowStep at)
    {
        using var cancel = new CancellationTokenSource();
        var r = Workflow.Run(Chapters(), new(Fix: new(), Merge: true, Epub: new(), Folder: Folder("out")), s => s,
            began: (step, _) => { if (step == at) cancel.Cancel(); }, cancel: cancel.Token);
        Assert.True(r.Cancelled);
        Assert.Null(r.FailedAt);
        Assert.Empty(r.Saved);
        Assert.Empty(Names(Folder("out")));
        Assert.Equal(["1.txt", "2.txt"], Names(Path.Combine(_dir, "book")));
    }

    [Fact]
    public void Stopped_while_a_step_is_reporting_nothing_is_saved()
    {
        using var cancel = new CancellationTokenSource();
        var r = Workflow.Run(Chapters(), new(Fix: new(), Merge: true, Epub: new(), Folder: Folder("out")), s => s,
            progress: new Stopper(cancel), cancel: cancel.Token);
        Assert.True(r.Cancelled);
        Assert.Empty(r.Saved);
        Assert.Empty(Names(Folder("out")));
    }

    private sealed class Stopper(CancellationTokenSource cancel) : IProgress<FileProgress>
    {
        public void Report(FileProgress value) => cancel.Cancel();
    }

    [Fact]
    public void Files_of_the_same_name_from_two_folders_both_arrive()
    {
        var r = Run([Save(@"a\1.txt", "하나"), Save(@"b\1.txt", "둘")], new(Fix: new(), Epub: new(), Folder: Folder("out")));
        Assert.Equal(["1 (2).epub", "1.epub"], Names(Folder("out")));
        Assert.Contains("둘", EpubConverter.ToText(r.Final[1], Plain).Text);
    }

    [Fact]
    public void Nothing_is_left_in_the_temporary_folder()
    {
        var root = Path.Combine(Path.GetTempPath(), "FileNexusSuite");
        var before = Directory.Exists(root) ? Directory.GetDirectories(root, "workflow-*").Length : 0;
        Run(Chapters(), new(Fix: new(), Merge: true, Epub: new(), Folder: Folder("out")));
        Assert.Equal(before, Directory.Exists(root) ? Directory.GetDirectories(root, "workflow-*").Length : 0);
    }
}
