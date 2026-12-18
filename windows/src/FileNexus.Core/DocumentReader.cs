using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace FileNexus.Core;

/// <summary>Plain-text extraction for Text Merger inputs.</summary>
public static partial class DocumentReader
{
    public static string Read(string path, string encoding = "utf-8") => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".docx" => ReadDocx(path),
        ".xlsx" => ReadXlsx(path),
        ".hwpx" => ReadHwpx(path),
        ".pdf" => PdfTextReader.Read(path),
        _ => TextEncodings.ReadText(path, encoding),
    };

    // ── Shared ZIP/XML helpers ───────────────────────────────────

    private static XElement? LoadXml(ZipArchive zip, string name)
    {
        var entry = zip.GetEntry(name) ?? zip.Entries.FirstOrDefault(e => e.FullName.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (entry == null) return null;
        using var s = entry.Open();
        return XDocument.Load(s, LoadOptions.PreserveWhitespace).Root;
    }

    private static IEnumerable<XElement> Kids(this XElement? e, string name) =>
        e?.Elements().Where(c => c.Name.LocalName == name) ?? [];

    private static IEnumerable<XElement> Kids(this IEnumerable<XElement> es, string name) => es.SelectMany(e => e.Kids(name));

    private static string? Attr(this XElement? e, string name) =>
        e?.Attributes().FirstOrDefault(a => a.Name.LocalName == name)?.Value;

    internal static string Resolve(string part, string target)
    {
        if (target.StartsWith('/')) return target[1..];
        var stack = new List<string>(part.Split('/')[..^1]);
        foreach (var s in target.Split('/'))
            if (s == "..") { if (stack.Count > 0) stack.RemoveAt(stack.Count - 1); }
            else if (s != ".") stack.Add(s);
        return string.Join('/', stack);
    }

    /// <summary>Relationship id → (type suffix, part name).</summary>
    private static Dictionary<string, (string Type, string Part)> Relationships(ZipArchive zip, string part)
    {
        int slash = part.LastIndexOf('/');
        var rels = LoadXml(zip, part[..(slash + 1)] + "_rels/" + part[(slash + 1)..] + ".rels");
        var map = new Dictionary<string, (string, string)>();
        foreach (var r in rels.Kids("Relationship"))
            if (r.Attr("TargetMode") != "External" && r.Attr("Id") is { } id)
                map[id] = ((r.Attr("Type") ?? "").Split('/')[^1], Resolve(part, r.Attr("Target") ?? ""));
        return map;
    }

    private static string MainPart(ZipArchive zip, string fallback) =>
        Relationships(zip, "").Values.FirstOrDefault(r => r.Type == "officeDocument").Part ?? fallback;

    // ── DOCX ─────────────────────────────────────────────────────

    /// <summary>
    /// Body text in document order. Table rows become tab-separated lines (v1.x skipped tables).
    /// Text boxes, headers and footers are not included.
    /// </summary>
    public static string ReadDocx(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        var doc = LoadXml(zip, MainPart(zip, "word/document.xml")) ?? throw new InvalidDataException("Not a DOCX file");
        var lines = new List<string>();
        foreach (var body in doc.Kids("body")) DocxBlocks(body, lines);
        return string.Join('\n', lines);
    }

    /// <summary>Wrappers such as content controls and tracked insertions hold ordinary text.</summary>
    private static bool IsDocxWrapper(XElement e) => e.Name.LocalName is "sdt" or "sdtContent" or "ins" or "smartTag" or "customXml";

    private static void DocxBlocks(XElement parent, List<string> lines)
    {
        foreach (var e in parent.Elements())
            if (e.Name.LocalName == "p") lines.Add(ParagraphText(e));
            else if (e.Name.LocalName == "tbl")
                foreach (var row in Unwrapped(e, "tr"))
                    lines.Add(string.Join('\t', Unwrapped(row, "tc").Select(cell =>
                    {
                        var inner = new List<string>();
                        DocxBlocks(cell, inner);
                        return CellLine(inner);
                    })));
            else if (IsDocxWrapper(e)) DocxBlocks(e, lines);
    }

    private static IEnumerable<XElement> Unwrapped(XElement parent, string name) =>
        parent.Elements().SelectMany(e => e.Name.LocalName == name ? [e] : IsDocxWrapper(e) ? Unwrapped(e, name) : []);

    /// <summary>Keeps one table cell on one line and free of column separators.</summary>
    private static string CellLine(IEnumerable<string> paragraphs) =>
        string.Join(' ', paragraphs.Select(t => Py.Strip(t.Replace('\t', ' ').Replace('\n', ' '))).Where(t => t.Length > 0));

    private static string ParagraphText(XElement p)
    {
        var sb = new StringBuilder();
        void Walk(XElement parent)
        {
            foreach (var child in parent.Elements())
                if (child.Name.LocalName == "r") RunText(child, sb);
                else if (child.Name.LocalName == "hyperlink" || IsDocxWrapper(child)) Walk(child);
        }
        Walk(p);
        return sb.ToString();
    }

    private static void RunText(XElement run, StringBuilder sb)
    {
        foreach (var e in run.Elements())
            sb.Append(e.Name.LocalName switch
            {
                "t" => e.Value,
                "tab" or "ptab" => "\t",
                "cr" => "\n",
                "br" => e.Attr("type") is null or "textWrapping" ? "\n" : "",
                "noBreakHyphen" => "-",
                _ => "",
            });
    }

    // ── HWPX (KS X 6101) ─────────────────────────────────────────

    [GeneratedRegex(@"^section(\d+)\.xml$", RegexOptions.IgnoreCase)] private static partial Regex SectionName();

    public static string ReadHwpx(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        var sections = HwpxSections(zip);
        if (sections.Count == 0) throw new InvalidDataException("Not an HWPX file");
        return string.Join("\n\n", sections.Select(name =>
        {
            var lines = new List<string>();
            foreach (var p in LoadXml(zip, name).Kids("p"))
            {
                var text = string.Concat(p.Kids("run").Kids("t").Select(InlineText));
                if (text.Length > 0) lines.Add(text);
                foreach (var row in p.Descendants().Where(e => e.Name.LocalName == "tbl").Kids("tr"))
                    lines.Add(string.Join('\t', row.Kids("tc").Select(tc =>
                        CellLine(tc.Descendants().Where(e => e.Name.LocalName == "p")
                            .Select(c => string.Concat(c.Kids("run").Kids("t").Select(InlineText)))))));
            }
            return string.Join('\n', lines);
        }));
    }

    /// <summary>Text including what follows tabs and line breaks (v1.x dropped it), without tracked deletions.</summary>
    private static string InlineText(XElement t)
    {
        var sb = new StringBuilder();
        bool deleted = false;
        foreach (var n in t.Nodes())
            if (n is XText x) { if (!deleted) sb.Append(x.Value); }
            else if (n is XElement e)
                switch (e.Name.LocalName)
                {
                    case "deleteBegin": deleted = true; break;
                    case "deleteEnd": deleted = false; break;
                    case "tab" when !deleted: sb.Append('\t'); break;
                    case "lineBreak" when !deleted: sb.Append('\n'); break;
                    case "nbSpace" or "fwSpace" when !deleted: sb.Append(' '); break;
                    case "hyphen" when !deleted: sb.Append('-'); break;
                }
        return sb.ToString();
    }

    private static List<string> HwpxSections(ZipArchive zip)
    {
        var named = zip.Entries.Select(e => e.FullName)
            .Select(n => (Name: n, Match: SectionName().Match(n.Split('/')[^1])))
            .Where(x => x.Match.Success)
            .ToDictionary(x => x.Name, x => BigInteger.Parse(x.Match.Groups[1].Value), StringComparer.OrdinalIgnoreCase);
        const string opf = "Contents/content.hpf";
        var package = LoadXml(zip, opf);
        var hrefs = new Dictionary<string, string>();
        foreach (var i in package.Kids("manifest").Kids("item"))
            if (i.Attr("id") is { } id && i.Attr("href") is { } href) hrefs[id] = href;
        var spine = new List<string>();
        foreach (var r in package.Kids("spine").Kids("itemref"))
            if (hrefs.TryGetValue(r.Attr("idref") ?? "", out var href))
            {
                var name = named.ContainsKey(href) ? href : Resolve(opf, href);
                if (named.ContainsKey(name)) spine.Add(name);
            }
        return spine.Count > 0 ? spine : [.. named.OrderBy(n => n.Value).Select(n => n.Key)];
    }

    // ── XLSX ─────────────────────────────────────────────────────

    private enum CellFormat { General, Date, Duration }

    [GeneratedRegex("\".*?\"|\\[(?!hh?\\]|mm?\\]|ss?\\])[^\\]]*\\]")] private static partial Regex FormatNoise();
    [GeneratedRegex(@"(?<![_\\])[dmhysDMHYS]")] private static partial Regex DateToken();
    [GeneratedRegex(@"\[hh?\]|\[mm?\]|\[ss?\]", RegexOptions.IgnoreCase)] private static partial Regex DurationToken();

    public static string ReadXlsx(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        var bookPart = MainPart(zip, "xl/workbook.xml");
        var book = LoadXml(zip, bookPart) ?? throw new InvalidDataException("Not an XLSX file");
        var rels = Relationships(zip, bookPart);
        XElement? Part(string type) => rels.Values.FirstOrDefault(r => r.Type == type).Part is { } p ? LoadXml(zip, p) : null;

        var shared = Part("sharedStrings").Kids("si").Select(RichText).ToList();
        var formats = CellFormats(Part("styles"));
        var epoch = book.Kids("workbookPr").FirstOrDefault().Attr("date1904") is "1" or "true"
            ? new DateTime(1904, 1, 1) : new DateTime(1899, 12, 30);

        var lines = new List<string>();
        foreach (var sheet in book.Kids("sheets").Kids("sheet"))
        {
            var relId = sheet.Attributes().FirstOrDefault(a => a.Name.LocalName == "id" && a.Name.NamespaceName != "")?.Value;
            if (relId == null || !rels.TryGetValue(relId, out var rel) || rel.Type != "worksheet") continue;
            lines.Add($"[{sheet.Attr("name")}]");
            if (LoadXml(zip, rel.Part) is { } ws) SheetRows(ws, shared, formats, epoch, lines);
        }
        return string.Join('\n', lines);
    }

    private static void SheetRows(XElement ws, List<string> shared, CellFormat[] formats, DateTime epoch, List<string> lines)
    {
        // The declared size only sets the minimum width. v1.x also cut off anything outside it,
        // which lost data in files whose exporter wrote a wrong size.
        int width = 0;
        if (ws.Kids("dimension").FirstOrDefault().Attr("ref") is { } dim) width = Column(dim.Split(':')[^1]);

        int expected = 1, rowNo = 0;
        foreach (var row in ws.Kids("sheetData").Kids("row"))
        {
            rowNo = int.TryParse(row.Attr("r"), NumberStyles.Float, CultureInfo.InvariantCulture, out var r) ? r : rowNo + 1;
            // a sheet has no more rows than this; a file that says otherwise must not make us fill millions of lines
            if (rowNo is < 1 or > MaxRows) throw new InvalidDataException($"row {rowNo}");
            if ((long)(rowNo - expected) * Math.Max(1, width) > MaxPadding) throw new InvalidDataException($"row {rowNo}");
            for (; expected < rowNo; expected++) lines.Add(new string('\t', Math.Max(0, width - 1)));
            expected = rowNo + 1;

            var cells = new Dictionary<int, string>();
            int col = 0;
            foreach (var c in row.Kids("c"))
            {
                col = c.Attr("r") is { } at ? Column(at) : col + 1;
                cells[col] = CellText(c, shared, formats, epoch);
            }
            int n = cells.Keys.Append(width).Max();
            lines.Add(string.Join('\t', Enumerable.Range(1, n).Select(i => cells.GetValueOrDefault(i, ""))));
        }
    }

    /// <summary>The size of a sheet in Excel, and how many blanks between two rows are still believed.</summary>
    private const int MaxRows = 1_048_576, MaxColumns = 16_384, MaxPadding = 50_000_000;

    private static int Column(string reference)
    {
        int n = 0;
        foreach (var ch in reference)
            if (char.IsAsciiLetter(ch) && (n = n * 26 + (char.ToUpperInvariant(ch) - 'A' + 1)) > MaxColumns) throw new InvalidDataException($"column {reference}");
        return n;
    }

    private static string RichText(XElement si) =>
        string.Concat(si.Elements().Select(e => e.Name.LocalName switch
        {
            "t" => e.Value,
            "r" => string.Concat(e.Kids("t").Select(t => t.Value)),
            _ => "",
        })).Replace("x005F_", "");

    private static CellFormat[] CellFormats(XElement? styles)
    {
        var custom = new Dictionary<int, string>();
        foreach (var f in styles.Kids("numFmts").Kids("numFmt"))
            if (int.TryParse(f.Attr("numFmtId"), out var id)) custom[id] = f.Attr("formatCode") ?? "";
        return [.. styles.Kids("cellXfs").Kids("xf").Select(xf =>
        {
            _ = int.TryParse(xf.Attr("numFmtId"), out var id);
            if (!custom.TryGetValue(id, out var code))
                return id switch { 46 => CellFormat.Duration, (>= 14 and <= 22) or 45 or 47 => CellFormat.Date, _ => CellFormat.General };
            code = code.Split(';')[0];
            if (!DateToken().IsMatch(FormatNoise().Replace(code, ""))) return CellFormat.General;
            return DurationToken().IsMatch(code) ? CellFormat.Duration : CellFormat.Date;
        })];
    }

    private static string CellText(XElement c, List<string> shared, CellFormat[] formats, DateTime epoch)
    {
        var type = c.Attr("t") ?? "n";
        if (type == "inlineStr") return c.Kids("is").FirstOrDefault() is { } s ? RichText(s) : "";
        var v = c.Kids("v").FirstOrDefault()?.Value;
        if (string.IsNullOrEmpty(v)) return "";
        switch (type)
        {
            case "s": return int.TryParse(v, out var i) && i >= 0 && i < shared.Count ? shared[i] : "";
            case "b": return v.Trim() == "0" ? "False" : "True";
            case "n": break;
            default: return v;
        }
        var format = int.TryParse(c.Attr("s"), out var style) && style < formats.Length ? formats[style] : CellFormat.General;
        if (format != CellFormat.General) return DateText(double.Parse(v, CultureInfo.InvariantCulture), format, epoch);
        return v.AsSpan().IndexOfAny('.', 'E', 'e') >= 0
            ? Py.FloatRepr(double.Parse(v, CultureInfo.InvariantCulture))
            : BigInteger.Parse(v, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
    }

    private static string DateText(double value, CellFormat format, DateTime epoch)
    {
        if (format == CellFormat.Duration)
        {
            if (Math.Abs(value) >= 1e9) return "#VALUE!";
            long days = (long)Math.Floor(value);
            long rest = (long)Math.Round((value - days) * 86400e6, MidpointRounding.ToEven);
            if (rest == 86400000000L) { days++; rest = 0; }
            long sec = rest / 1000000, milli = (long)Math.Round(rest % 1000000 / 1000.0, MidpointRounding.ToEven);
            if (milli == 1000) { sec++; milli = 0; }
            var t = $"{sec / 3600}:{sec / 60 % 60:00}:{sec % 60:00}" + (milli > 0 ? $".{milli:000}000" : "");
            return days == 0 ? t : $"{days} day{(Math.Abs(days) == 1 ? "" : "s")}, {t}";
        }
        double day = Math.Floor(value);
        long ms = (long)Math.Round((value - day) * 86400000, MidpointRounding.ToEven);
        string frac = ms % 1000 > 0 ? $".{ms % 1000:000}000" : "";
        if (value is >= 0 and < 1 && ms < 86400000)
            return TimeSpan.FromMilliseconds(ms).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture) + frac;
        // Excel believes 1900 was a leap year
        if (value is > 0 and < 60 && epoch.Year == 1899) day++;
        try { return epoch.AddDays(day).AddMilliseconds(ms).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + frac; }
        catch (ArgumentOutOfRangeException) { return "#VALUE!"; }
    }
}
