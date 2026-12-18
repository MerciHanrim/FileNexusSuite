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
    public void EmptyLinesOfABookAreReallyEmpty()
    {
        const string html = "<html><body>\n  <p>One</p>\n\n    <p>&nbsp;</p>\n  <p>Two words</p>\n</body></html>";
        Assert.DoesNotContain(HtmlText.ToText(html, true).Split('\n'), line => line.Length > 0 && line.Trim().Length == 0);
        var epub = BatchConverter.ToEpub([Save("a.txt", "첫 장\n하나\n둘")], "", new(), false).Created[0];
        Assert.EndsWith("하나\n\n둘", EpubConverter.ToText(epub, Plain with { TrimBlankLines = true }).Text);
    }

    [Fact]
    public void Named_characters_of_a_page_are_kept()
    {
        Assert.Equal("\u201C그래\u2026\u201D\nQ&A &lt; \u00C9 &unknown;", HtmlText.ToText("<p>&ldquo;그래&hellip;&rdquo;</p><p>Q&amp;A &amp;lt; &Eacute; &unknown;</p>", false));
    }

    [Fact]
    public void Windows_line_ends_and_a_byte_order_mark_leave_nothing_behind()
    {
        var text = HtmlText.ToText("\uFEFF<html><body><p>One</p>\r\n<p>Two</p>\r\n</body></html>", false);
        Assert.Equal("One\n\nTwo", text);
    }

    [Fact]
    public void Detects_encoding_and_uses_file_name_as_title()
    {
        var a = Save("가을.txt", "첫 줄\n안녕하세요 반갑습니다.\n오늘은 날씨가 맑습니다.", "cp949");
        var r = BatchConverter.ToEpub([a], "", new(Title: " "), false);
        Assert.Equal("■ 가을", Title(Assert.Single(r.Created)));
        Assert.Contains("안녕하세요 반갑습니다.", EpubConverter.ToText(r.Created[0], Plain).Text);
        Assert.Equal("■ 제목", Title(BatchConverter.ToEpub([a], "", new(Title: "제목"), true).Created[0]));
    }

    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    [Fact]
    public void Cover_goes_in_front_and_images_come_out_again()
    {
        var image = Path.Combine(_dir, "그림.jpg");   // a wrong ending does not matter
        File.WriteAllBytes(image, Png);
        var cover = EpubCover.Load(image);
        Assert.Equal("image/png", cover.Type);
        var epub = BatchConverter.ToEpub([Save("a.txt", "첫 장\n본문입니다.")], "", new("A & B", Cover: cover), false).Created[0];

        using (var zip = System.IO.Compression.ZipFile.OpenRead(epub))
        {
            using var reader = new StreamReader(zip.GetEntry("OEBPS/content.opf")!.Open());
            var opf = System.Xml.Linq.XDocument.Parse(reader.ReadToEnd());
            var items = opf.Descendants().Where(e => e.Name.LocalName == "item").ToDictionary(e => (string)e.Attribute("id")!, e => (string)e.Attribute("href")!);
            var named = (string)opf.Descendants().Single(e => e.Name.LocalName == "meta").Attribute("content")!;
            Assert.Equal(Png.Length, zip.GetEntry("OEBPS/" + items[named])!.Length);
            Assert.Equal("cover", (string)opf.Descendants().First(e => e.Name.LocalName == "itemref").Attribute("idref")!);
            using var page = new StreamReader(zip.GetEntry("OEBPS/cover.xhtml")!.Open());
            Assert.Contains("src=\"cover.png\"", page.ReadToEnd());
        }

        var r = BatchConverter.ToText([epub, epub], "", Plain with { Images = true }, "utf-8", false);
        Assert.Equal(2, r.Images);
        Assert.Equal(["a (2)_images", "a (3)_images"], r.ImageFolders.Select(f => Path.GetFileName(f)!));
        Assert.Equal(Png, File.ReadAllBytes(Path.Combine(r.ImageFolders[0], "cover.png")));
        Assert.DoesNotContain("cover", File.ReadAllText(r.Created[0]));
    }

    [Fact]
    public void Other_files_are_no_cover_and_books_without_images_get_no_folder()
    {
        Assert.Throws<InvalidDataException>(() => EpubCover.Load(Save("x.png", "text")));
        var epub = BatchConverter.ToEpub([Save("a.txt", "글")], "", new(), false).Created[0];
        Assert.Empty(BatchConverter.ToText([epub], "", Plain with { Images = true }, "utf-8", false).ImageFolders);
        Assert.Empty(Directory.GetDirectories(_dir));
    }

    [Fact]
    public void Image_names_cannot_lead_out_of_the_folder()
    {
        var epub = Path.Combine(_dir, "x.epub");
        using (var zip = System.IO.Compression.ZipFile.Open(epub, System.IO.Compression.ZipArchiveMode.Create))
            foreach (var (name, text) in new[]
            {
                ("META-INF/container.xml", "<rootfile full-path=\"c.opf\"/>"),
                ("c.opf", "<item id=\"1\" href=\"../../evil.png\" media-type=\"image/png\"/><item id=\"2\" href=\"b/evil.png\" media-type=\"image/png\"/><item id=\"3\" href=\"a%20b.png\" media-type=\"image/png\"/>"),
                ("../../evil.png", "1"), ("b/evil.png", "2"), ("a b.png", "3"),
            })
            {
                using var w = new StreamWriter(zip.CreateEntry(name).Open());
                w.Write(text);
            }
        var folder = Path.Combine(_dir, "out", "in");
        Assert.Equal(3, EpubConverter.ExtractImages(epub, folder));
        Assert.Equal(["a b.png", "evil (2).png", "evil.png"], Directory.GetFiles(folder).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal));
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

    [Fact]
    public void StoppingKeepsTheFinishedFiles()
    {
        using var stop = new CancellationTokenSource();
        var told = new List<ConvertedFile>();
        var files = new[] { Save("s1.txt", "하나"), Save("s2.txt", " \n"), Save("s3.txt", "셋") };
        var r = BatchConverter.ToEpub(files, "", new(), false, cancel: stop.Token, finished: f => { told.Add(f); if (told.Count == 2) stop.Cancel(); });
        Assert.Equal(files[..2], told.Select(f => f.Source));
        Assert.Equal(told[0].Saved, Assert.Single(r.Created));
        Assert.Null(told[1].Saved);
        Assert.NotNull(told[1].Error);
        Assert.Single(r.Failures);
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
