using FileNexus.Core;

namespace FileNexus.Core.Tests;

public sealed class FolderRenameTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("fns").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    private string At(string relative) => Path.Combine(_dir, relative.Replace('/', '\\'));
    private void Make(params string[] files)
    {
        foreach (var f in files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(At(f))!);
            File.WriteAllText(At(f), f);
        }
    }
    /// <summary>All files, relative, with the content that tells where they came from.</summary>
    private string State() => string.Join(' ', Directory.GetFiles(_dir, "*", SearchOption.AllDirectories)
        .Select(p => $"{Path.GetRelativePath(_dir, p).Replace('\\', '/')}={File.ReadAllText(p)}").Order(StringComparer.Ordinal));
    private RenamePair To(string path, string name) => new(At(path), name);
    private string Show(GroupScan s) => string.Join(" | ", s.Groups.Select(g => $"{Path.GetRelativePath(_dir, g.Folder)}: {string.Join(',', g.Items.Select(Path.GetFileName))}"));

    [Fact]
    public void Folders_are_renamed_together_with_what_is_inside_and_back()
    {
        Make("a/x/1.txt", "a/y/2.txt", "b/x/3.txt");
        var before = State();
        // listed from the outside in, names swapped on both levels, one change of case only
        var plan = RenameBatch.Plan([To("a", "b"), To("b", "a"), To("a/x", "y"), To("a/y", "x"), To("b/x", "X")]);
        Assert.Empty(plan.Skipped);
        var r = RenameBatch.Apply(plan.Renames);
        Assert.Empty(r.Failures);
        Assert.Equal("a/X/3.txt=b/x/3.txt b/x/2.txt=a/y/2.txt b/y/1.txt=a/x/1.txt", State());

        var after = RenameBatch.After(r);
        Assert.Equal(At("b/y/1.txt"), after(At("a/x/1.txt")));
        Assert.Equal(_dir, after(_dir));

        var undo = RenameBatch.Undo(r.Done);
        Assert.Empty(undo.Failures);
        Assert.Equal(before, State());
        Assert.Equal(At("a/x/1.txt"), RenameBatch.AfterUndo(undo)(At("b/y/1.txt")));
        Assert.Empty(RenameBatch.Remaining(r.Done, undo));
    }

    [Fact]
    public async Task A_locked_folder_is_tried_again_and_failures_stay_consistent()
    {
        Make("a/x/1.txt", "b/2.txt");
        var open = File.OpenRead(At("a/x/1.txt"));
        var release = Task.Delay(900).ContinueWith(_ => open.Dispose());
        Assert.Equal(2, RenameBatch.Apply([To("a", "c"), To("a/x", "z")]).Done.Count);
        await release;

        // the outer folder cannot be renamed, the inner one can
        using var cancel = new CancellationTokenSource(500);
        RenameResult r;
        using (File.OpenRead(At("c/z/1.txt")))
            r = RenameBatch.Apply([To("c", "d"), To("b", "e")], cancel: cancel.Token);
        Assert.Single(r.Failures);
        Assert.True(Directory.Exists(At("c")));
    }

    [Fact]
    public void Undo_can_be_tried_again_after_a_failure()
    {
        Make("a/x/1.txt");
        var r = RenameBatch.Apply([To("a", "b"), To("a/x", "y")]);
        Directory.CreateDirectory(At("a"));   // the old name is taken
        var undo = RenameBatch.Undo(r.Done);
        Assert.Equal(2, undo.Failures.Count);
        var left = RenameBatch.Remaining(r.Done, undo);
        Assert.Equal(2, left.Count);
        Directory.Delete(At("a"));
        Assert.Empty(RenameBatch.Undo(left).Failures);
        Assert.Equal("a/x/1.txt=a/x/1.txt", State());
    }

    private sealed class OnReport(Action<int> action) : IProgress<int> { public void Report(int value) => action(value); }

    [Fact]
    public void Stopping_halfway_keeps_what_is_needed_to_undo()
    {
        Make("a/1.txt", "a/2.txt", "a/3.txt", "a/4.txt");
        var before = State();
        using var cancel = new CancellationTokenSource();
        var r = RenameBatch.Apply([To("a", "b"), To("a/1.txt", "x1"), To("a/2.txt", "x2"), To("a/3.txt", "x3"), To("a/4.txt", "x4")],
            new OnReport(n => { if (n == 2) cancel.Cancel(); }), cancel.Token);
        Assert.Equal(2, r.Done.Count);
        Assert.Equal("a/3.txt=a/3.txt a/4.txt=a/4.txt a/x1=a/1.txt a/x2=a/2.txt", State());
        RenameBatch.Undo(r.Done);
        Assert.Equal(before, State());
    }

    [Fact]
    public void Scans_subfolders_as_groups()
    {
        Make("p/2/a.txt", "p/10/deep/b.txt", "p/.git/c.txt", "lone/d.txt");
        var s = GroupScanner.Folders([At("p") + "\\", At("p"), At("lone")], []);
        Assert.Equal("p: 2,10 | p\\10: deep", Show(s));
        Assert.Equal([At("lone")], s.Empty);
        // a known parent is not added again, but is not reported as empty either
        var again = GroupScanner.Folders([At("p")], [At("P")]);
        Assert.Equal("p\\10: deep", Show(again));
        Assert.Empty(again.Empty);
    }

    [Fact]
    public void Scans_files_and_looks_deeper_only_without_files()
    {
        Make("p/10.txt", "p/2.txt", "p/.hidden", "p/Thumbs.db", "p/sub/a.txt", "q/2/b.txt", "q/10/c/d.txt", "r/desktop.ini");
        var s = GroupScanner.Files([At("p"), At("q"), At("r"), At("missing")], []);
        Assert.Equal("p: 2.txt,10.txt | q\\2: b.txt | q\\10\\c: d.txt", Show(s));
        Assert.Equal([At("r")], s.Empty);
        Assert.NotEmpty(s.Errors);
    }
}
