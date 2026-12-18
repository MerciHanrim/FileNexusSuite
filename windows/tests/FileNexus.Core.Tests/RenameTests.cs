using FileNexus.Core;

namespace FileNexus.Core.Tests;

public sealed class RenameTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("fns").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    /// <summary>Creates files whose content is their original name.</summary>
    private string[] Make(params string[] names) => [.. names.Select(n =>
    {
        var p = Path.Combine(_dir, n);
        File.WriteAllText(p, n);
        return p;
    })];

    /// <summary>"name=original name" of every file.</summary>
    private string State() => string.Join(' ', Directory.GetFiles(_dir).Order(StringComparer.Ordinal).Select(p => $"{Path.GetFileName(p)}={File.ReadAllText(p)}"));

    private static Func<string, string?> Map(params (string From, string To)[] map) => n => map.FirstOrDefault(m => m.From == n).To;

    [Fact]
    public void Chains_circles_and_case_changes_work_and_can_be_undone()
    {
        var files = Make("a", "b", "c", "x", "y", "Low");
        var plan = RenameBatch.Plan(files, Map(("a", "b"), ("b", "c"), ("c", "d"), ("x", "y"), ("y", "x"), ("Low", "LOW")));
        Assert.Empty(plan.Skipped);
        var before = State();
        var r = RenameBatch.Apply(plan.Renames);
        Assert.Empty(r.Failures);
        Assert.Equal(6, r.Done.Count);
        Assert.Equal("LOW=Low b=a c=b d=c x=y y=x", State());
        Assert.Empty(RenameBatch.Undo(r.Done).Failures);
        Assert.Equal(before, State());
    }

    [Fact]
    public void Plan_skips_conflicts_and_whatever_they_block()
    {
        var files = Make("a", "b", "c", "p", "q", "bad");
        Make("taken");
        // c cannot move, so b cannot take its name, and a cannot take b's
        var plan = RenameBatch.Plan(files, Map(("a", "b"), ("b", "c"), ("c", "TAKEN"), ("p", "same"), ("q", "SAME"), ("bad", "x/y")));
        Assert.Equal(["p"], plan.Renames.Select(p => Path.GetFileName(p.Path)));
        Assert.Equal(["a", "b", "bad", "c", "q"], plan.Skipped.Select(s => Path.GetFileName(s.Path)).Order());
        Assert.Equal(SkipReason.InvalidName, plan.Skipped.Single(s => s.NewName == "x/y").Reason);
        Assert.Equal(SkipReason.SameTarget, plan.Skipped.Single(s => s.NewName == "SAME").Reason);
        Assert.Equal(3, plan.Skipped.Count(s => s.Reason == SkipReason.TargetExists));
    }

    [Fact]
    public void Undo_only_touches_files_that_were_renamed()
    {
        var files = Make("1", "2", "3");
        var plan = RenameBatch.Plan(files, n => n + "n");
        Make("2n");   // appears after the preview
        var r = RenameBatch.Apply(plan.Renames);
        Assert.Equal("2", Assert.Single(r.Failures).Name);
        Assert.Equal("1n=1 2=2 2n=2n 3n=3", State());
        RenameBatch.Undo(r.Done);
        Assert.Equal("1=1 2=2 2n=2n 3=3", State());
    }

    [Fact]
    public void A_locked_file_in_a_circle_loses_nothing()
    {
        var files = Make("a", "b");
        var plan = RenameBatch.Plan(files, Map(("a", "b"), ("b", "a")));
        using (File.Open(files[1], FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.NotEmpty(RenameBatch.Apply(plan.Renames).Failures);
        Assert.Equal("a=a b=b", State());
    }

    [Fact]
    public void A_locked_file_in_a_circle_of_three_can_still_be_undone()
    {
        var files = Make("a", "b", "c");
        var plan = RenameBatch.Plan(files, Map(("a", "b"), ("b", "c"), ("c", "a")));
        RenameResult r;
        using (File.Open(files[1], FileMode.Open, FileAccess.Read, FileShare.Read))
            r = RenameBatch.Apply(plan.Renames);
        Assert.NotEmpty(r.Failures);
        Assert.Empty(RenameBatch.Undo(r.Done).Failures);
        Assert.Equal("a=a b=b c=c", State());
    }

    [Theory]
    [InlineData("n.txt", TagPosition.Front, false, "[a] [b] n.txt")]
    [InlineData("n.txt", TagPosition.Back, false, "n [a] [b].txt")]
    [InlineData("[b] n.txt", TagPosition.Front, true, "[a] [b] n.txt")]
    [InlineData("[b] n [a].txt", TagPosition.Front, true, null)]
    public void Adds_several_tags_in_the_typed_order(string name, TagPosition position, bool skip, string? expected) =>
        Assert.Equal(expected, NameRules.AddTags(name, ["a", "b"], "[{tag}]", position, skip));

    [Theory]
    [InlineData("[자막] 드라마.mp4", "[{tag}]", TagPosition.Front, "[완결] 드라마.mp4")]
    [InlineData("[A][B] 드라마 [1080p].mp4", "[{tag}]", TagPosition.Front, "[완결] 드라마 [1080p].mp4")]
    [InlineData("[A] 드라마 [1080p].mp4", "[{tag}]", TagPosition.Back, "[A] 드라마 [완결].mp4")]
    [InlineData("드라마 [완결] 1화.mp4", "[{tag}]", TagPosition.Front, "[완결] 드라마 1화.mp4")]
    [InlineData("드라마.mp4", "[{tag}]", TagPosition.Front, "[완결] 드라마.mp4")]
    [InlineData("[자막].mp4", "[{tag}]", TagPosition.Front, "[완결].mp4")]
    [InlineData("[완결] 드라마.mp4", "[{tag}]", TagPosition.Front, null)]
    [InlineData("(자막) [A] 드라마.mp4", "({tag})", TagPosition.Front, "(완결) 드라마.mp4")]
    [InlineData("#자막 #HD 드라마.mp4", "#{tag}", TagPosition.Front, "#완결 드라마.mp4")]
    [InlineData("드라마 -01.mp4", "-{tag}", TagPosition.Back, "드라마 -01 -완결.mp4")]
    public void Replaces_the_tags_on_that_side(string name, string format, TagPosition position, string? expected) =>
        Assert.Equal(expected, NameRules.AddTags(name, ["완결"], format, position, skipExisting: false, replaceExisting: true));

    [Theory]
    [InlineData("[완결] 드라마.mp4", null)]
    [InlineData("[자막] 드라마.mp4", "[완결] [HD] 드라마.mp4")]
    [InlineData("[HD] [자막] 드라마.mp4", "[완결] [HD] 드라마.mp4")]
    public void Skip_and_replace_work_together(string name, string? expected) =>
        Assert.Equal(expected, NameRules.AddTags(name, expected == null ? ["완결"] : ["완결", "HD"], replaceExisting: true));

    [Fact]
    public void Scans_only_the_top_folder_when_asked()
    {
        Make("a.mkv", "b.txt");
        Directory.CreateDirectory(Path.Combine(_dir, "sub"));
        File.WriteAllText(Path.Combine(_dir, "sub", "c.mkv"), "");
        bool Mkv(string p) => p.EndsWith(".mkv");
        Assert.Equal(["a.mkv"], FileScanner.Scan([_dir], Mkv, recursive: false).Select(Path.GetFileName));
        Assert.Equal(["a.mkv", "c.mkv"], FileScanner.Scan([_dir], Mkv).Select(Path.GetFileName));
    }
}
