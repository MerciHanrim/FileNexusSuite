using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace FileNexus.Core;

public enum ChapterMode { Separator, EmptyLines, Single }

/// <param name="Images">Also save the images of the book, in a folder next to the text.</param>
public sealed record EpubToTextOptions(
    bool KeepTitles = true, bool Separator = false, bool TrimBlankLines = false, string AuthorLabel = "Author: ", bool Images = false);

public sealed record EpubMetadata(
    string Title = "Untitled", string Author = "Unknown", string Language = "ko",
    string Encoding = "utf-8", ChapterMode Mode = ChapterMode.Separator, EpubCover? Cover = null);

public static partial class EpubConverter
{
    [GeneratedRegex(@"full-path\s*=\s*(?:""([^""]+)""|'([^']+)')")] private static partial Regex FullPath();
    [GeneratedRegex(@"<dc:title[^>]*>(.*?)</dc:title>", RegexOptions.Singleline)] private static partial Regex Title();
    [GeneratedRegex(@"<dc:creator[^>]*>(.*?)</dc:creator>", RegexOptions.Singleline)] private static partial Regex Creator();
    [GeneratedRegex(@"<item\s+([^>]+?)/?>", RegexOptions.Singleline)] private static partial Regex Item();
    [GeneratedRegex(@"\bid\s*=\s*[""'](.*?)[""']")] private static partial Regex Id();
    [GeneratedRegex(@"href\s*=\s*[""'](.*?)[""']")] private static partial Regex Href();
    [GeneratedRegex(@"media-type\s*=\s*[""'](.*?)[""']")] private static partial Regex MediaType();
    [GeneratedRegex(@"<spine[^>]*>(.*?)</spine>", RegexOptions.Singleline)] private static partial Regex Spine();
    [GeneratedRegex(@"idref\s*=\s*[""'](.*?)[""']")] private static partial Regex IdRef();
    [GeneratedRegex(@"\.(x?html?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)] private static partial Regex HtmlName();
    [GeneratedRegex(@"\.(jpe?g|png|gif|svg|webp|bmp)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)] private static partial Regex ImageName();
    [GeneratedRegex(@"\n{3,}")] private static partial Regex BlankRuns();
    [GeneratedRegex(@"\n[ \t]*(?:={3,}|-{3,}|\*{3,}|~{3,}|_{3,}|─{3,})[ \t]*\n")] private static partial Regex ChapterRule();

    /// <summary>An open book: its package file and the files listed there, by their id.</summary>
    private sealed class Book : IDisposable
    {
        private readonly ZipArchive _zip;
        private readonly Dictionary<string, ZipArchiveEntry> _entries = new(StringComparer.OrdinalIgnoreCase);
        public string Opf { get; }
        public Dictionary<string, (string Href, string Type)> Manifest { get; } = [];

        public Book(string path)
        {
            _zip = ZipFile.OpenRead(path);
            try
            {
                foreach (var e in _zip.Entries) _entries.TryAdd(e.FullName, e);
                (Opf, var root) = Open();
                foreach (Match m in Item().Matches(Opf))
                {
                    var attrs = m.Groups[1].Value;
                    var (id, href, type) = (Id().Match(attrs), Href().Match(attrs), MediaType().Match(attrs));
                    if (id.Success && href.Success)
                    {
                        // the link is written from the folder of the OPF, and may climb out of it with ../
                        var written = root + href.Groups[1].Value.Split('#')[0];
                        var resolved = DocumentReader.Resolve(root, HtmlText.Unescape(href.Groups[1].Value).Split('#')[0]);
                        Manifest[id.Groups[1].Value] = (Find(written) == null && Find(resolved) != null ? resolved : written, type.Groups[1].Value.ToLowerInvariant());
                    }
                }
            }
            catch { _zip.Dispose(); throw; }
        }

        private (string Opf, string Root) Open()
        {
            var full = FullPath().Match(Load("META-INF/container.xml"));
            if (!full.Success) throw new InvalidDataException("OPF not found");
            var path = full.Groups[1].Value + full.Groups[2].Value;
            int slash = path.LastIndexOf('/');
            return (Load(path), slash >= 0 ? path[..(slash + 1)] : "");
        }

        private string Load(string name) => _entries.TryGetValue(name, out var e) ? ReadUtf8(e) : throw new InvalidDataException($"{name} not found");

        /// <summary>The file behind a link, which may be written with %20 and the like.</summary>
        public ZipArchiveEntry? Find(string href) =>
            _entries.TryGetValue(href, out var e) || _entries.TryGetValue(Uri.UnescapeDataString(href), out e) ? e : null;

        public void Dispose() => _zip.Dispose();
    }

    /// <summary>Saves the images of a book under their own names. The folder is only created when there are some.</summary>
    /// <returns>How many there were.</returns>
    public static int ExtractImages(string path, string folder)
    {
        using var book = new Book(path);
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int count = 0;
        foreach (var (href, type) in book.Manifest.Values)
        {
            if (!(type.Length > 0 ? type.StartsWith("image/") : ImageName().IsMatch(href)) || book.Find(href) is not { } entry) continue;
            // only the last part: a path in the book must not lead out of the folder
            var name = string.Concat(entry.FullName.Split('/', '\\')[^1].Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).TrimEnd('.', ' ');
            if (name.Length == 0) name = $"image{count + 1}";
            var free = name;
            for (int n = 2; !taken.Add(free); n++) free = $"{Path.GetFileNameWithoutExtension(name)} ({n}){Path.GetExtension(name)}";
            Directory.CreateDirectory(folder);
            entry.ExtractToFile(Path.Combine(folder, free));
            count++;
        }
        return count;
    }

    public static (string Text, int Chapters) ToText(string path, EpubToTextOptions o, IProgress<int>? progress = null)
    {
        using var book = new Book(path);
        var (opf, manifest) = (book.Opf, book.Manifest);

        var output = new List<string>();
        var title = Meta(Title(), opf);
        if (title.Length > 0)
        {
            output.Add($"■ {title}");
            if (Meta(Creator(), opf) is { Length: > 0 } author) output.Add(o.AuthorLabel + author);
            output.Add("");
        }

        int chapters = 0;
        var lastPageTitle = "";
        var pages = IdRef().Matches(Spine().Match(opf).Groups[1].Value);
        for (int i = 0; i < pages.Count; i++)
        {
            var r = pages[i];
            progress?.Report(i * 95 / pages.Count);
            if (!manifest.TryGetValue(r.Groups[1].Value, out var item)) continue;
            // a malformed spine can list images or fonts; only real documents become text
            bool skip = item.Type.Length > 0
                ? item.Type is not ("application/xhtml+xml" or "text/html" or "text/x-oeb1-document")
                : !HtmlName().IsMatch(item.Href);
            if (skip || book.Find(item.Href) is not { } entry) continue;
            var html = ReadUtf8(entry);
            var text = HtmlText.ToText(html, o.KeepTitles);
            if (o.KeepTitles && !Py.IsBlank(text) && !HtmlText.HasHeading(html))
            {
                // the page title stands in for a missing heading, unless it only repeats something
                var pageTitle = HtmlText.PageTitle(html);
                if (pageTitle.Length > 0 && pageTitle != title && pageTitle != lastPageTitle && pageTitle != Py.Strip(text.Split('\n')[0]))
                    text = Py.Strip($"■ {pageTitle}\n\n{text}");
                lastPageTitle = pageTitle;
            }
            if (Py.IsBlank(text)) continue;
            if (o.Separator && chapters > 0) output.Add("\n" + new string('─', 40) + "\n");
            output.Add(text);
            chapters++;
        }
        var result = string.Join('\n', output);
        return (o.TrimBlankLines ? BlankRuns().Replace(result, "\n\n") : result, chapters);
    }

    private static string Meta(Regex rx, string opf) =>
        rx.Match(opf) is { Success: true } m ? HtmlText.Unescape(Py.Strip(m.Groups[1].Value)) : "";

    private static string ReadUtf8(ZipArchiveEntry e)
    {
        using var ms = new MemoryStream();
        using (var s = e.Open()) s.CopyTo(ms);
        return Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
    }

    /// <summary>Writes an EPUB 2 book and returns the number of chapters.</summary>
    public static int FromText(string textPath, string epubPath, EpubMetadata meta, IProgress<int>? progress = null)
    {
        var text = HtmlText.StripIllegalXml(TextEncodings.ReadText(textPath, meta.Encoding));
        var chapters = SplitChapters(text, meta.Mode);
        if (chapters.Count == 0) throw new InvalidDataException("No chapters found");

        var uid = Guid.NewGuid();
        var (title, author, lang) = (HtmlText.Escape(meta.Title), HtmlText.Escape(meta.Author), meta.Language);
        using var zip = new ZipArchive(File.Create(epubPath), ZipArchiveMode.Create);
        void Add(string name, string content, CompressionLevel level = CompressionLevel.SmallestSize)
        {
            using var s = zip.CreateEntry(name, level).Open();
            s.Write(Encoding.UTF8.GetBytes(content));
        }

        // EPUB requires mimetype to be first and stored uncompressed
        Add("mimetype", "application/epub+zip", CompressionLevel.NoCompression);
        Add("META-INF/container.xml",
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?><container version=\"1.0\" xmlns=\"urn:oasis:names:tc:opendocument:xmlns:container\"><rootfiles>" +
            "<rootfile full-path=\"OEBPS/content.opf\" media-type=\"application/oebps-package+xml\"/></rootfiles></container>");
        Add("OEBPS/style.css",
            "body{font-family:serif;line-height:1.9;margin:1.5em;}h1{font-size:1.4em;margin:1.2em 0 .6em;}p{margin:.4em 0;text-indent:1em;}");

        StringBuilder items = new(), spine = new(), nav = new();
        string coverMeta = "", guide = "";
        if (meta.Cover is { } cover)
        {
            var image = "cover" + cover.Extension;
            // images are compressed already
            using (var s = zip.CreateEntry("OEBPS/" + image, CompressionLevel.NoCompression).Open()) s.Write(cover.Data);
            Add("OEBPS/cover.xhtml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.1//EN\" \"http://www.w3.org/TR/xhtml11/DTD/xhtml11.dtd\">" +
                $"<html xmlns=\"http://www.w3.org/1999/xhtml\" xml:lang=\"{lang}\"><head><title>{title}</title><style type=\"text/css\">@page{{margin:0;}}body{{margin:0;text-align:center;}}img{{max-width:100%;max-height:100%;}}</style></head>" +
                $"<body><div><img src=\"{image}\" alt=\"{title}\"/></div></body></html>");
            items.Append($"<item id=\"cover-image\" href=\"{image}\" media-type=\"{cover.Type}\"/><item id=\"cover\" href=\"cover.xhtml\" media-type=\"application/xhtml+xml\"/>");
            spine.Append("<itemref idref=\"cover\"/>");
            (coverMeta, guide) = ("<meta name=\"cover\" content=\"cover-image\"/>", $"<guide><reference type=\"cover\" title=\"{title}\" href=\"cover.xhtml\"/></guide>");
        }
        for (int i = 0; i < chapters.Count; i++)
        {
            progress?.Report(10 + (int)(i * 85L / chapters.Count));
            int n = i + 1;
            var file = $"chapter{n:000}.xhtml";
            var heading = HtmlText.Escape(chapters[i].Title);
            var body = string.Join('\n', chapters[i].Content.Split('\n').Where(l => !Py.IsBlank(l))
                .Select(l => $"  <p>{HtmlText.Escape(Py.Strip(l))}</p>"));
            Add($"OEBPS/{file}",
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?><!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.1//EN\" \"http://www.w3.org/TR/xhtml11/DTD/xhtml11.dtd\">" +
                $"<html xmlns=\"http://www.w3.org/1999/xhtml\" xml:lang=\"{lang}\"><head><title>{heading}</title><link rel=\"stylesheet\" type=\"text/css\" href=\"style.css\"/></head>" +
                $"<body><h1>{heading}</h1>\n{body}\n</body></html>");
            items.Append($"<item id=\"ch{n}\" href=\"{file}\" media-type=\"application/xhtml+xml\"/>");
            spine.Append($"<itemref idref=\"ch{n}\"/>");
            nav.Append($"<navPoint id=\"np{n}\" playOrder=\"{n}\"><navLabel><text>{heading}</text></navLabel><content src=\"{file}\"/></navPoint>");
        }
        Add("OEBPS/toc.ncx",
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?><ncx xmlns=\"http://www.daisy.org/z3986/2005/ncx/\" version=\"2005-1\">" +
            $"<head><meta name=\"dtb:uid\" content=\"urn:uuid:{uid}\"/></head><docTitle><text>{title}</text></docTitle><navMap>{nav}</navMap></ncx>");
        Add("OEBPS/content.opf",
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?><package xmlns=\"http://www.idpf.org/2007/opf\" version=\"2.0\" unique-identifier=\"BookId\">" +
            "<metadata xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:opf=\"http://www.idpf.org/2007/opf\">" +
            $"<dc:title>{title}</dc:title><dc:creator opf:role=\"aut\">{author}</dc:creator>" +
            $"<dc:language>{lang}</dc:language><dc:identifier id=\"BookId\">urn:uuid:{uid}</dc:identifier>{coverMeta}</metadata>" +
            "<manifest><item id=\"ncx\" href=\"toc.ncx\" media-type=\"application/x-dtbncx+xml\"/>" +
            $"<item id=\"css\" href=\"style.css\" media-type=\"text/css\"/>{items}</manifest><spine toc=\"ncx\">{spine}</spine>{guide}</package>");
        return chapters.Count;
    }

    private static List<(string Title, string Content)> SplitChapters(string text, ChapterMode mode)
    {
        string[] parts = mode switch
        {
            ChapterMode.Separator => ChapterRule().Split(text),
            ChapterMode.EmptyLines => BlankRuns().Split(text),
            _ => [text],
        };
        var chapters = new List<(string, string)>();
        for (int i = 0; i < parts.Length; i++)
        {
            var body = Py.Strip(parts[i]);
            if (body.Length == 0) continue;
            var title = $"Chapter {i + 1}";
            int nl = body.IndexOf('\n');
            if (nl >= 0 && Py.Len(body[..nl]) < 60 && !body[..nl].EndsWith('.') && Py.Strip(body[..nl]) is { Length: > 0 } first)
                (title, body) = (first, body[(nl + 1)..].TrimStart('\n'));
            chapters.Add((title, body));
        }
        return chapters;
    }
}
