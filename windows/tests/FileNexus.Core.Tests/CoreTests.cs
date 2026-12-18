using System.IO.Compression;
using System.Text;
using FileNexus.Core;

namespace FileNexus.Core.Tests;

public sealed class CoreTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("fns").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    private string Save(string name, byte[] data)
    {
        var p = Path.Combine(_dir, name);
        File.WriteAllBytes(p, data);
        return p;
    }

    // ── Encodings ────────────────────────────────────────────────

    [Theory]
    [InlineData("cp949", "안녕하세요. 반갑습니다.\n오늘은 날씨가 좋네요. 똠방각하")]
    [InlineData("shift_jis", "こんにちは。今日はいい天気ですね。\nファイルを追加します。")]
    [InlineData("gbk", "你好，今天天气很好。请选择要合并的文件，然后点击开始按钮。这个程序支持多种语言。")]
    [InlineData("big5", "你好，今天天氣很好。請選擇要合併的檔案，然後點擊開始按鈕。這個程式支援多種語言。")]
    [InlineData("utf-8", "한글 テスト 中文 😀")]
    [InlineData("utf-8-sig", "한글")]
    [InlineData("utf-16", "한글 abc")]
    public void Reads_back_what_was_saved(string encoding, string text)
    {
        var r = TextEncodings.ReadSafe(Save("a.txt", TextEncodings.Encode(text, encoding)));
        Assert.Equal((text, encoding, false), (r.Text, r.Encoding, r.Lossy));
    }

    [Fact]
    public void Character_cut_by_the_sample_boundary_does_not_lower_confidence()
    {
        // one ASCII byte shifts every 2-byte character across the 32 KB boundary
        var data = TextEncodings.Encode("a" + string.Concat(Enumerable.Repeat("가나다라 마바사. ", 5000)), "cp949");
        foreach (var shift in new[] { 0, 1 })
        {
            var d = TextEncodings.Detect(Save("b.txt", data[shift..]));
            Assert.Equal("cp949", d.Name);
            Assert.True(d.Confidence >= 0.7);
        }
    }

    [Fact]
    public void Damage_is_counted_once_and_located()
    {
        byte[] raw = [.. "첫 줄\n둘째 "u8, 0xFF, .. "줄"u8];
        var (text, failures, total) = TextEncodings.DecodeTracked(raw, "utf-8");
        Assert.Equal("첫 줄\n둘째 \uFFFD줄", text);
        Assert.Equal(1, total);
        Assert.Equal(new DecodeFailure(15, "0xFF", 2, 4, "첫 줄 둘째 \uFFFD줄"), Assert.Single(failures));
    }

    [Theory]
    [InlineData("shift_jis", "〜−")]
    [InlineData("big5", "•①あア")]
    public void Characters_v1_could_save_are_still_saved(string encoding, string text)
    {
        Assert.False(TextEncodings.CheckCompat(text, encoding).Lossy);
        Assert.DoesNotContain((byte)'?', TextEncodings.Encode(text, encoding));
    }

    [Fact]
    public void Reports_characters_that_would_be_lost()
    {
        var c = TextEncodings.CheckCompat("가가나 abc", "shift_jis");
        Assert.Equal((true, 2, 3, 7), (c.Lossy, c.DistinctBad, c.TotalBad, c.TotalChars));
    }

    [Fact]
    public void Recommends_a_legacy_encoding_only_when_all_files_agree_confidently()
    {
        Assert.Equal("CP949", TextEncodings.RecommendSaveEncoding([new("cp949", 0.9), new("cp949", 0.7)]));
        Assert.Equal("UTF-8", TextEncodings.RecommendSaveEncoding([new("cp949", 0.9), new("cp949", 0.6)]));
        Assert.Equal("UTF-8", TextEncodings.RecommendSaveEncoding([new("cp949", 0.9), new("gbk", 0.9)]));
        Assert.Equal("UTF-8", TextEncodings.RecommendSaveEncoding([]));
    }

    // ── Line fixer ───────────────────────────────────────────────

    [Fact]
    public void Joins_broken_lines()
    {
        var o = new LineFixOptions(Language: LanguageMode.Korean);
        foreach (var fix in new Func<string, string>[] { s => LineFixer.Fix(s, o).Text, s => LineFixer.FixBulk(s, o).Text })
        {
            Assert.Equal("그는 천천히 걸었다.\n끝.", fix("그는 천천히\n걸었다.\n끝."));
            Assert.Equal("그는 천천히 걸었다.", fix("그는 천천히 \n  걸었다."));
            Assert.Equal("彼はゆっくりと歩いた。", fix("彼はゆっくりと\n歩いた。"));
            Assert.Equal("他慢慢地走，然后停下。", fix("他慢慢地走，\n然后停下。"));
            Assert.Equal("그는 東京에서 왔다.", fix("그는\n東京에서\n왔다."));
        }
        Assert.Equal("a well-known fact by Dr. Kim.\n---\nnext",
            LineFixer.Fix("a well-known fact by Dr.\nKim.\n---\nnext", o with { Language = LanguageMode.English }).Text);
        Assert.Equal("information here", LineFixer.Fix("infor-\nmation\nhere", o with { Language = LanguageMode.English }).Text);
    }

    [Fact]
    public void Splits_long_lines_at_sentences()
    {
        Assert.Equal(["하나. 둘.", "셋은 조금 길다."], LineFixer.SplitLongLine("하나. 둘. 셋은 조금 길다.", 10));
    }

    // ── EPUB ─────────────────────────────────────────────────────

    [Fact]
    public void Epub_round_trip_with_uncompressed_mimetype_first()
    {
        var src = Save("a.txt", Encoding.UTF8.GetBytes("1장\r\n본문 <하나> & 둘\r\n---\r\n2장\r\n본문"));
        var epub = Path.Combine(_dir, "a.epub");
        Assert.Equal(2, EpubConverter.FromText(src, epub, new("제목", "한림")));

        var head = File.ReadAllBytes(epub);
        Assert.Equal(0, BitConverter.ToInt16(head, 8));   // stored
        Assert.Equal("mimetype", Encoding.ASCII.GetString(head, 30, 8));

        var (text, chapters) = EpubConverter.ToText(epub, new(TrimBlankLines: true));
        Assert.Equal(2, chapters);
        Assert.Equal("■ 제목\nAuthor: 한림\n\n■ 1장\n\n본문 <하나> & 둘\n■ 2장\n\n본문", text.Replace("\n \n", "\n\n").Replace("\n\n\n", "\n\n"));
        Assert.DoesNotContain("장\n", EpubConverter.ToText(epub, new(KeepTitles: false)).Text);
    }

    [Theory]
    [InlineData("<h2>1장</h2><p>글</p>", "1장", "■ 1장|글")]
    [InlineData("<h2>시작</h2><p>글</p>", "1장 - 시작", "■ 시작|글")]
    [InlineData("<p>글</p>", "1장", "■ 1장|글")]
    [InlineData("<h1><img/></h1><p>글</p>", "1장", "■ 1장|■|글")]
    [InlineData("<p>1장</p><p>글</p>", "1장", "1장|글")]
    [InlineData("<p>글</p>", "책", "글")]
    [InlineData("<img/>", "Cover", "")]
    [InlineData("<header>머리</header><p>글</p>", "책", "머리|글")]
    public void Chapter_titles_appear_once(string body, string pageTitle, string expected)
    {
        var epub = Path.Combine(_dir, "t.epub");
        using (var zip = new System.IO.Compression.ZipArchive(File.Create(epub), System.IO.Compression.ZipArchiveMode.Create))
        {
            void Add(string name, string text) { using var w = new StreamWriter(zip.CreateEntry(name).Open()); w.Write(text); }
            Add("META-INF/container.xml", "<rootfile full-path=\"c.opf\"/>");
            Add("c.opf", "<dc:title>책</dc:title><item id=\"a\" href=\"%EC%9E%A5%201.xhtml\" media-type=\"application/xhtml+xml\"/><spine><itemref idref=\"a\"/></spine>");
            Add("장 1.xhtml", $"<html><head><title>{pageTitle}</title></head><body>{body}</body></html>");
        }
        var lines = EpubConverter.ToText(epub, new()).Text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Skip(1);
        Assert.Equal(expected, string.Join('|', lines));
    }

    [Fact]
    public void A_book_whose_pages_lie_beside_the_folder_of_its_index_is_read()
    {
        var epub = Path.Combine(_dir, "up.epub");
        using (var zip = new System.IO.Compression.ZipArchive(File.Create(epub), System.IO.Compression.ZipArchiveMode.Create))
        {
            void Add(string name, string text) { using var w = new StreamWriter(zip.CreateEntry(name).Open()); w.Write(text); }
            Add("META-INF/container.xml", "<rootfile full-path=\"OEBPS/package/c.opf\"/>");
            Add("OEBPS/package/c.opf", "<dc:title>책</dc:title><item id=\"a\" href=\"../Text/a&amp;b.xhtml\" media-type=\"application/xhtml+xml\"/><spine><itemref idref=\"a\"/></spine>");
            Add("OEBPS/Text/a&b.xhtml", "<html><body><p>본문입니다</p></body></html>");
        }
        Assert.Contains("본문입니다", EpubConverter.ToText(epub, new()).Text);
    }

    // ── Spreadsheets ─────────────────────────────────────────────

    [Fact]
    public void Wrong_declared_sheet_size_does_not_lose_cells()
    {
        var path = Path.Combine(_dir, "a.xlsx");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            void Add(string name, string xml) { using var w = new StreamWriter(zip.CreateEntry(name).Open()); w.Write(xml); }
            const string r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            Add("_rels/.rels", $"<Relationships><Relationship Id='a' Type='{r}/officeDocument' Target='xl/workbook.xml'/></Relationships>");
            Add("xl/_rels/workbook.xml.rels", $"<Relationships><Relationship Id='b' Type='{r}/worksheet' Target='s.xml'/></Relationships>");
            Add("xl/workbook.xml", $"<workbook xmlns:r='{r}'><sheets><sheet name='S' r:id='b'/></sheets></workbook>");
            Add("xl/s.xml", "<worksheet><dimension ref='A1'/><sheetData><row r='1'><c r='A1'><v>1</v></c><c r='C1'><v>2.50</v></c></row><row r='3'><c r='B3'><v>1e24</v></c></row></sheetData></worksheet>");
        }
        Assert.Equal("[S]\n1\t\t2.5\n\n\t1e+24", DocumentReader.Read(path));
    }

    // ── Names ────────────────────────────────────────────────────

    [Theory]
    [InlineData("[완결] [A] 제목.txt", "제목.txt")]
    [InlineData("제목.txt", null)]
    [InlineData("[완결].txt", null)]
    public void Removes_leading_tags(string name, string? expected) => Assert.Equal(expected, NameRules.RemoveTag(name));

    [Theory]
    [InlineData("제목 007.txt", "제목 7.txt")]
    [InlineData("2024-01-01.txt", null)]
    [InlineData("10.txt", null)]
    public void Removes_leading_zeros(string name, string? expected) => Assert.Equal(expected, NameRules.RemoveLeadingZeros(name));

    [Fact]
    public void Renaming_rules()
    {
        Assert.Equal(["01", "02-3", "10"], NameRules.SmartNumbers([[@"C:\a\Season 1", @"C:\a\Season 2-3", @"C:\a\Season 10"]]).Select(p => p.NewName));
        Assert.Equal(["book-1.txt", "book-2.jpg"], NameRules.NumberFiles([(@"C:\book", [@"C:\book\x.txt", @"C:\book\y.jpg"])]).Select(p => p.NewName));
        Assert.Equal(["a2", "a10", "b1"], new[] { "b1", "a10", "a2" }.Order(NaturalNameComparer.Instance));
    }

    [Fact]
    public void Finds_rename_conflicts()
    {
        RenamePair[] pairs = [new(@"C:\a\1.txt", "x.txt"), new(@"C:\a\2.txt", "x.txt"), new(@"C:\a\3.txt", "old.txt"), new(@"C:\a\4.txt", "1.txt")];
        Assert.Equal(["'x.txt'  ← duplicate in batch", "'old.txt'  ← conflicts with existing"],
            NameRules.FindConflicts(pairs, _ => ["1.txt", "2.txt", "3.txt", "4.txt", "old.txt"]));
    }

    [Theory]
    [InlineData("cp949", "한글 문장입니다 ", 0xFF)]
    [InlineData("cp949", "한글 문장입니다 ", 0x80)]
    [InlineData("shift_jis", "日本語ｱｲｳの文章です ", 0xFD)]
    public void Bytes_that_windows_code_pages_accept_silently_count_as_damage(string encoding, string text, int bad)
    {
        var good = TextEncodings.Encode(text, encoding);
        var (read, failures, total) = TextEncodings.DecodeTracked([.. good, (byte)bad, .. good, (byte)bad], encoding);
        Assert.Equal((text + "\uFFFD" + text + "\uFFFD", 2), (read, total));
        Assert.Equal([good.Length, good.Length * 2 + 1], failures.Select(f => f.BytePosition));
        Assert.Equal($"0x{bad:X2}", failures[0].BadBytesHex);
        Assert.True(TextEncodings.ReadSafe(Save("bad.txt", [.. good, (byte)bad])).Lossy);
    }

    [Theory]
    [InlineData("cp949", "한글", 0xB0)]
    [InlineData("shift_jis", "日本", 0x83)]
    [InlineData("gbk", "简体", 0xB0)]
    [InlineData("big5", "繁體", 0xA4)]
    public void Damage_does_not_take_the_next_character_with_it(string encoding, string text, int half)
    {
        var good = TextEncodings.Encode(text, encoding);
        byte[] raw = [.. good, (byte)half, (byte)'\r', (byte)'\n', .. good, (byte)half, (byte)' ', .. good];
        var expected = $"{text}\uFFFD\n{text}\uFFFD {text}";
        Assert.Equal(expected, TextEncodings.NormalizeNewlines(TextEncodings.DecodeTracked(raw, encoding).Text));
        Assert.Equal(expected, TextEncodings.ReadText(Save("half.txt", raw), encoding));
    }

    [Fact]
    public void Damaged_files_get_plain_line_ends_like_intact_ones()
    {
        byte[] raw = [.. Encoding.UTF8.GetBytes("첫 줄입니다 그리고 이어서\r\n"), 0xFF, .. Encoding.UTF8.GetBytes("\r\n셋째 줄입니다\r\n")];
        var r = TextEncodings.ReadSafe(Save("crlf.txt", raw));
        Assert.True(r.Lossy);
        Assert.DoesNotContain('\r', r.Text!);
    }

    [Fact]
    public void A_few_bad_bytes_do_not_make_UTF8_another_encoding()
    {
        var line = Encoding.UTF8.GetBytes("정상 문장입니다. 오늘은 날씨가 맑습니다.\n");
        var r = TextEncodings.ReadSafe(Save("utf8.txt", [.. line, 0xFF, .. line, 0xB0, .. line]));
        Assert.Equal(("utf-8", 2), (r.Encoding, r.TotalFailures));
        Assert.Contains("\uFFFD정상 문장입니다.", r.Text);
        Assert.Equal("cp949", TextEncodings.Detect(Save("ko.txt", [.. TextEncodings.Encode("정상 문장입니다. 오늘은 날씨가 맑습니다.", "cp949"), 0xFF])).Name);
    }
}
