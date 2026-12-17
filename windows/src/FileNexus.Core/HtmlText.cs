using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace FileNexus.Core;

/// <summary>Small HTML/XML helpers used by the EPUB converter.</summary>
public static partial class HtmlText
{
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    [GeneratedRegex(@"<script[\s\S]*?</script>", I)] private static partial Regex Script();
    [GeneratedRegex(@"<style[\s\S]*?</style>", I)] private static partial Regex Style();
    [GeneratedRegex(@"<head\b[^>]*>([\s\S]*?)</head>", I)] private static partial Regex Head();
    [GeneratedRegex(@"<title\b[^>]*>([\s\S]*?)</title>", I)] private static partial Regex Title();
    [GeneratedRegex(@"<h([1-6])\b[^>]*>([\s\S]*?)</h\1>", I)] private static partial Regex Heading();
    [GeneratedRegex(@"<h[1-6]\b[^>]*>[\s\S]*?</h[1-6]>", I)] private static partial Regex AnyHeading();
    [GeneratedRegex(@"<(p|div|br|section|li|tr)\b[^>]*>", I)] private static partial Regex Block();
    [GeneratedRegex(@"<[^>]+>")] private static partial Regex Tag();
    [GeneratedRegex(@"[ \t]+")] private static partial Regex Spaces();
    [GeneratedRegex(@"(?<=\n) +(?=\r?\n)")] private static partial Regex BlankLine();
    [GeneratedRegex(@"&#([0-9]+);")] private static partial Regex DecimalRef();
    [GeneratedRegex(@"&#x([0-9a-fA-F]+);")] private static partial Regex HexRef();
    [GeneratedRegex(@"&[a-z]+;")] private static partial Regex NamedRef();

    /// <summary>The page title. Readers do not show it, so it is not part of the text.</summary>
    public static string PageTitle(string html) =>
        Py.Strip(Spaces().Replace(Unescape(Title().Match(Head().Match(html).Groups[1].Value).Groups[1].Value).ReplaceLineEndings(" "), " "));

    public static bool HasHeading(string html) => Heading().Matches(html).Any(m => !Py.IsBlank(Unescape(Tag().Replace(m.Groups[2].Value, ""))));

    public static string ToText(string html, bool keepTitles)
    {
        html = Head().Replace(html, "", 1);
        html = Style().Replace(Script().Replace(html, ""), "");
        html = keepTitles
            ? Heading().Replace(html, m => "\n\n■ " + Py.Strip(Tag().Replace(m.Groups[2].Value, "")) + "\n\n")
            : AnyHeading().Replace(html, "\n");
        html = Tag().Replace(Block().Replace(html, "\n"), "");
        // the indentation of the HTML source would leave a space in empty lines, which then do not count as empty
        return Py.Strip(BlankLine().Replace(Spaces().Replace(Unescape(html), " "), ""));
    }

    public static string Unescape(string s)
    {
        s = s.Replace("&amp;", "&").Replace("&lt;", "<").Replace("&gt;", ">")
             .Replace("&quot;", "\"").Replace("&apos;", "'").Replace("&#39;", "'").Replace("&nbsp;", " ");
        s = DecimalRef().Replace(s, m => CodePoint(m.Groups[1].Value, NumberStyles.None));
        s = HexRef().Replace(s, m => CodePoint(m.Groups[1].Value, NumberStyles.AllowHexSpecifier));
        return NamedRef().Replace(s, "");
    }

    private static string CodePoint(string digits, NumberStyles style) =>
        uint.TryParse(digits, style, CultureInfo.InvariantCulture, out var n) && n >= 0x20 && Rune.IsValid(n)
            ? new Rune(n).ToString() : "";

    public static string StripIllegalXml(string s)
    {
        StringBuilder? sb = null;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            bool pair = char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]);
            bool ok = pair || c is '\t' or '\n' or '\r' or (>= ' ' and <= '퟿') or (>= '' and <= '�');
            if (!ok) { sb ??= new StringBuilder(s, 0, i, s.Length); continue; }
            sb?.Append(c);
            if (pair) { i++; sb?.Append(s[i]); }
        }
        return sb?.ToString() ?? s;
    }

    public static string Escape(string s) => StripIllegalXml(s)
        .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&apos;");
}
