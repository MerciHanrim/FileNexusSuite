using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace FileNexus.Core;

/// <summary>
/// PDF text extraction. PdfPig supplies the positioned letters; grouping them into
/// words and lines follows pdfplumber's default algorithm, so ordinary pages match v1.x.
/// The one difference: lines are found by baseline, with a tolerance that follows the font size,
/// rather than by the top of the font box. That keeps emoji, icons, sub/superscripts and larger
/// or smaller words on the line they belong to.
/// </summary>
public static class PdfTextReader
{
    private const double Tolerance = 3;

    private readonly record struct Glyph(string Text, double X0, double X1, double Top, double Bottom, double Size, bool Upright);
    private readonly record struct Word(string Text, double Top, double Size);

    public static string Read(string path)
    {
        using var pdf = PdfDocument.Open(path);
        return string.Join("\n", pdf.GetPages().Select(PageText));
    }

    private static string PageText(Page page)
    {
        var glyphs = page.Letters.Where(l => !string.IsNullOrEmpty(l.Value)).Select(l => ToGlyph(l, page.Height));
        var words = new List<Word>();
        var run = new List<Glyph>();
        foreach (var g in glyphs)
        {
            if (run.Count > 0 && run[0].Upright != g.Upright) { AddWords(run, words); run.Clear(); }
            run.Add(g);
        }
        if (run.Count > 0) AddWords(run, words);
        return string.Join("\n", Cluster(words, w => w.Top, w => w.Size).Select(line => string.Join(' ', line.Select(w => w.Text))));
    }

    private static Glyph ToGlyph(Letter l, double pageHeight)
    {
        var (a, b) = (l.StartBaseLine, l.EndBaseLine);
        double dx = b.X - a.X, dy = b.Y - a.Y, size = l.PointSize;
        // a glyph the PDF gives no character for; v1.x printed the same marker
        var text = l.Value is [< ' ' and not ('\t' or '\n' or '\r')] ? $"(cid:{(int)l.Value[0]})" : l.Value;
        if (Math.Abs(dy) <= Math.Abs(dx) && dx >= 0)
            return new(text, a.X, b.X, pageHeight - a.Y, pageHeight - a.Y + size, size, true);
        double up = Math.Sign(-dy), x = a.X;   // which way the glyph's top points
        return new(text, Math.Min(x - 0.2 * up * size, x + 0.8 * up * size), Math.Max(x - 0.2 * up * size, x + 0.8 * up * size),
                   pageHeight - Math.Max(a.Y, b.Y), pageHeight - Math.Min(a.Y, b.Y), size, false);
    }

    private static void AddWords(List<Glyph> run, List<Word> words)
    {
        bool up = run[0].Upright;
        foreach (var line in Cluster(run, g => up ? g.Top : g.X0, g => g.Size))
        {
            var current = new List<Glyph>();
            void Flush()
            {
                if (current.Count == 0) return;
                var sb = new StringBuilder();
                foreach (var g in current) sb.Append(Expand(g.Text));
                // the biggest letter decides where the word sits, not a superscript inside it
                var main = current.MaxBy(g => g.Size);
                words.Add(new(sb.ToString(), up ? main.Top : current.Min(g => g.Top), main.Size));
                current.Clear();
            }
            foreach (var g in line.OrderBy(g => up ? g.X0 : g.Top))
            {
                if (Py.IsBlank(g.Text)) { Flush(); continue; }
                if (current.Count > 0 && Breaks(current[^1], g, up)) Flush();
                current.Add(g);
            }
            Flush();
        }
    }

    private static bool Breaks(Glyph p, Glyph c, bool up) => up
        ? c.X0 < p.X0 || c.X0 > p.X1 + Tolerance || Math.Abs(c.Top - p.Top) > LineTolerance(c.Size, p.Size)
        : c.Top < p.Top || c.Top > p.Bottom + Tolerance || Math.Abs(c.X0 - p.X0) > Tolerance;

    /// <summary>
    /// Between different sizes, half the larger letter: more than a superscript's offset, less than a line's.
    /// Equal sizes keep the strict tolerance so neighbouring columns are not merged.
    /// </summary>
    private static double LineTolerance(double a, double b) =>
        Math.Abs(a - b) < 0.5 ? Tolerance : Math.Max(Tolerance, 0.5 * Math.Max(a, b));

    /// <summary>Groups items whose sorted keys are close to their neighbour's; keeps input order inside a group.</summary>
    private static List<List<T>> Cluster<T>(List<T> items, Func<T, double> key, Func<T, double> size)
    {
        var order = Enumerable.Range(0, items.Count).OrderBy(i => key(items[i])).ToList();
        var groups = new List<List<int>>();
        for (int n = 0; n < order.Count; n++)
        {
            var item = items[order[n]];
            if (n == 0 || key(item) - key(items[order[n - 1]]) > LineTolerance(size(item), size(items[order[n - 1]])))
                groups.Add([]);
            groups[^1].Add(order[n]);
        }
        return [.. groups.Select(g => g.Order().Select(i => items[i]).ToList())];
    }

    private static string Expand(string s) => s switch
    {
        "ﬀ" => "ff", "ﬃ" => "ffi", "ﬄ" => "ffl", "ﬁ" => "fi", "ﬂ" => "fl", "ﬆ" or "ﬅ" => "st", _ => s,
    };
}
