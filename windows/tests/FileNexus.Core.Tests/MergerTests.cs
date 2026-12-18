using System.IO.Compression;
using System.Text;

namespace FileNexus.Core.Tests;

public sealed class MergerTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("fns").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    private string Save(string name, string text, string enc = "utf-8")
    {
        var p = Path.Combine(_dir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllBytes(p, TextEncodings.Encode(text, enc));
        return p;
    }

    private string Zip(string name, params (string Name, string Xml)[] parts)
    {
        var p = Path.Combine(_dir, name);
        using var zip = ZipFile.Open(p, ZipArchiveMode.Create);
        foreach (var (n, xml) in parts)
        {
            using var w = new StreamWriter(zip.CreateEntry(n).Open());
            w.Write(xml);
        }
        return p;
    }

    [Fact]
    public void Docx_keeps_tables_and_tracked_insertions()
    {
        var p = Zip("a.docx", ("word/document.xml", """
            <w:document xmlns:w="w"><w:body>
            <w:p><w:r><w:t>앞</w:t></w:r><w:ins><w:r><w:t>추가</w:t></w:r></w:ins><w:del><w:r><w:delText>삭제</w:delText></w:r></w:del></w:p>
            <w:tbl><w:tr><w:tc><w:p><w:r><w:t>이름</w:t></w:r></w:p></w:tc><w:tc><w:p><w:r><w:t>값</w:t><w:br/><w:t>둘</w:t></w:r></w:p><w:p><w:r><w:t>셋</w:t></w:r></w:p></w:tc></w:tr>
            <w:tr><w:tc><w:p/></w:tc><w:tc><w:p><w:r><w:t>1</w:t></w:r></w:p></w:tc></w:tr></w:tbl>
            <w:sdt><w:sdtContent><w:p><w:r><w:t>뒤</w:t></w:r></w:p></w:sdtContent></w:sdt>
            </w:body></w:document>
            """));
        Assert.Equal("앞추가\n이름\t값 둘 셋\n\t1\n뒤", DocumentReader.Read(p));
    }

    [Fact]
    public void Hwpx_keeps_text_after_tabs_and_line_breaks()
    {
        var p = Zip("a.hwpx", ("Contents/section0.xml", """
            <hs:sec xmlns:hs="s" xmlns:hp="p"><hp:p><hp:run><hp:t>가<hp:tab width="1"/>나<hp:lineBreak/>다<hp:deleteBegin/>지움<hp:deleteEnd/><hp:fwSpace/>라</hp:t></hp:run></hp:p>
            <hp:p><hp:run><hp:tbl><hp:tr><hp:tc><hp:subList><hp:p><hp:run><hp:t>칸<hp:tab/>하나</hp:t></hp:run></hp:p><hp:p><hp:run><hp:t>둘</hp:t></hp:run></hp:p></hp:subList></hp:tc><hp:tc/></hp:tr></hp:tbl></hp:run></hp:p></hs:sec>
            """));
        Assert.Equal("가\t나\n다 라\n칸 하나 둘\t", DocumentReader.Read(p));
    }

    [Fact]
    public void Scan_is_recursive_and_counts_legacy_hwp()
    {
        Save("b.txt", "b"); var a = Save("a.TXT", "a"); Save(@"sub\c.md", "c"); Save(@"sub\old.hwp", "x"); Save("skip.exe", "x");
        var r = TextMerger.Scan([a, _dir]);
        Assert.Equal(["a.TXT", "b.txt", "c.md"], r.Files.Select(Path.GetFileName));
        Assert.Equal(1, r.LegacyHwp);
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("한 줄", 1)]
    [InlineData("하나\r\n둘\r\n", 2)]
    public void Counts_lines(string text, int lines) => Assert.Equal(lines, TextMerger.Inspect(Save("n.txt", text)).Lines);

    [Fact]
    public void Korean_after_a_long_plain_start_is_still_read_as_Korean()
    {
        var file = TextMerger.Inspect(Save("late.csv", new string('a', 40000) + "\n한글 이름\n", "cp949"));
        Assert.NotEqual("utf-8", file.Encoding);
        Assert.EndsWith("한글 이름\n", TextMerger.Merge([file], false));
    }

    [Fact]
    public void Merges_with_and_without_separator()
    {
        MergeFile[] files = [TextMerger.Inspect(Save("1.txt", "안녕하세요\r\n", "cp949")), TextMerger.Inspect(Save("2.txt", "둘"))];
        Assert.Equal("안녕하세요\n\n둘", TextMerger.Merge(files, false));
        var rule = new string('─', 60);
        Assert.Equal($"{rule}\n▶ 1.txt\n{rule}\n안녕하세요\n\n{rule}\n▶ 2.txt\n{rule}\n둘", TextMerger.Merge(files, true));
        Assert.Throws<MergeReadException>(() => TextMerger.Merge([new(Path.Combine(_dir, "none.txt"), "utf-8", 1, 0)], false));
    }

    [Theory]
    [InlineData("UTF-8")]
    [InlineData("UTF-8-BOM")]
    [InlineData("EUC-KR")]
    [InlineData("CP949")]
    [InlineData("UTF-16")]
    [InlineData("Shift-JIS")]
    [InlineData("GBK")]
    [InlineData("Big5")]
    public void Saves_in_every_listed_encoding(string key)
    {
        var p = Save("out.txt", "이전 내용");
        TextMerger.Save(p, "漢字\nABC", key);
        Assert.Equal("漢字\r\nABC", File.ReadAllText(p, TextEncodings.Get(TextMerger.Codec(key))));
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Theory]
    [InlineData("EUC-KR")]
    [InlineData("CP949")]
    [InlineData("Shift-JIS")]
    [InlineData("GBK")]
    [InlineData("Big5")]
    public void One_question_mark_for_each_lost_character(string key) =>
        Assert.Equal("a?b??c"u8.ToArray(), TextEncodings.Encode("a😀b\u0E01😀c", TextMerger.Codec(key)));

    [Fact]
    public void Reorders_rows()
    {
        char[] abc = ['a', 'b', 'c', 'd', 'e'];
        Assert.Equal("bcade", new string([.. RowOrder.Step(abc, [1, 2], -1)!]));
        Assert.Equal("acdbe", new string([.. RowOrder.Step(abc, [1], 1) is { } s ? RowOrder.Step(s, [2], 1)! : []]));
        Assert.Null(RowOrder.Step(abc, [0, 3], -1));
        Assert.Equal("bdace", new string([.. RowOrder.Move(abc, [0, 2], 4)]));
        Assert.Equal("eabcd", new string([.. RowOrder.Move(abc, [4], 0)]));
        Assert.Equal("bcdea", new string([.. RowOrder.Move(abc, [0], 5)]));
    }
}
