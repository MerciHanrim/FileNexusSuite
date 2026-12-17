using System.Text;
using FileNexus.Core;

namespace FileNexus.Core.Tests;

public sealed class ConverterTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("fns").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    private string Save(string name, string text, string encoding = "utf-8")
    {
        var p = Path.Combine(_dir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllBytes(p, TextEncodings.Encode(text, encoding));
        return p;
    }

    private static readonly EpubToTextOptions Plain = new(KeepTitles: false);
    private static string Title(string epub) => EpubConverter.ToText(epub, Plain).Text.Split('\n')[0];
    private string[] Names() => [.. Directory.GetFiles(_dir).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal)];

    [Fact]
    public void Detects_encoding_and_uses_file_name_as_title()
    {
        var a = Save("가을.txt", "첫 줄\n안녕하세요 반갑습니다.\n오늘은 날씨가 맑습니다.", "cp949");
        var r = BatchConverter.ToEpub([a], "", new(Title: " "), false);
        Assert.Equal("■ 가을", Title(Assert.Single(r.Created)));
        Assert.Contains("안녕하세요 반갑습니다.", EpubConverter.ToText(r.Created[0], Plain).Text);
        Assert.Equal("■ 제목", Title(BatchConverter.ToEpub([a], "", new(Title: "제목"), true).Created[0]));
    }

    [Fact]
    public void Keeps_existing_files_unless_told_to_overwrite()
    {
        var a = Save("a.txt", "원본");
        var epub = BatchConverter.ToEpub([a], "", new(), false).Created[0];
        Assert.Equal(1, BatchConverter.CountExisting([epub], "", ".txt"));
        Assert.EndsWith("a (2).txt", BatchConverter.ToText([epub], "", Plain, "utf-8", false).Created[0]);
        Assert.Equal("원본", File.ReadAllText(a));
        Assert.Equal(a, BatchConverter.ToText([epub], "", Plain, "utf-8", true).Created[0]);
        Assert.NotEqual("원본", File.ReadAllText(a));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Same_names_from_two_folders_do_not_replace_each_other(bool overwrite)
    {
        string[] files = [Save(@"1\x.txt", "하나"), Save(@"2\x.txt", "둘")];
        Assert.Equal(2, BatchConverter.ToEpub(files, _dir, new(), overwrite).Created.Count);
        Assert.Equal(["x (2).epub", "x.epub"], Names());
    }

    [Fact]
    public void Bad_files_are_reported_and_leave_nothing_behind()
    {
        string[] files = [Save("bad.epub", "not a zip"), Path.Combine(_dir, "none.epub")];
        var r = BatchConverter.ToText(files, "", Plain, "utf-8", false);
        Assert.Empty(r.Created);
        Assert.Equal(["bad.epub", "none.epub"], r.Failures.Select(f => f.Name));
        Assert.Single(BatchConverter.ToEpub([Save("empty.txt", " \n")], "", new(), false).Failures);
        Assert.Equal(["bad.epub", "empty.txt"], Names());
    }

    [Fact]
    public void Reports_characters_the_encoding_cannot_hold()
    {
        var epub = BatchConverter.ToEpub([Save("a.txt", "첫\n별 😀 끝")], "", new(), false).Created;
        Assert.Single(BatchConverter.ToText(epub, "", Plain, "cp949", true).Lossy);
        Assert.Contains("별 ? 끝", File.ReadAllText(Path.Combine(_dir, "a.txt"), TextEncodings.Get("cp949")));
        Assert.Empty(BatchConverter.ToText(epub, "", Plain, "utf-8-sig", true).Lossy);
        Assert.Equal(Encoding.UTF8.Preamble.ToArray(), File.ReadAllBytes(Path.Combine(_dir, "a.txt"))[..3]);
    }

    private sealed class Steps : List<int>, IProgress<int> { public void Report(int value) => Add(value); }

    [Fact]
    public void Progress_follows_the_chapters()
    {
        var source = Save("a.txt", string.Join("\n\n\n", Enumerable.Range(1, 20).Select(i => $"{i}장\n글.")));
        var epub = Path.Combine(_dir, "a.epub");
        Steps write = [], read = [];
        Assert.Equal(20, EpubConverter.FromText(source, epub, new(Mode: ChapterMode.EmptyLines), write));
        EpubConverter.ToText(epub, Plain, read);
        foreach (var steps in new[] { write, read })
        {
            Assert.Equal(20, steps.Distinct().Count());
            Assert.Equal(steps.Order(), steps);
            Assert.All(steps, p => Assert.InRange(p, 0, 99));
        }
    }
}
