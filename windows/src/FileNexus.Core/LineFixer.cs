using System.Text;
using System.Text.RegularExpressions;

namespace FileNexus.Core;

public enum LanguageMode { Auto, Korean, English }

public sealed record LineFixOptions(
    bool JoinBrokenLines = true,
    bool CollapseBlankLines = true,
    int MaxBlankLines = 1,
    bool BlankLineAfterSentence = false,
    bool SplitLongLines = false,
    int MaxLineLength = 100,
    LanguageMode Language = LanguageMode.Auto);

public sealed record LineFixResult(string Text, int JoinedLines, int RemovedBlanks, int OriginalLines, int ResultLines);

/// <summary>Line-break correction shared by Text Fixer and Bulk Fixer.</summary>
public static partial class LineFixer
{
    private static readonly HashSet<char> SentenceEnd = [.. ".!?…。！？‥“”‘’」』）)}>]\"'"];
    private static readonly HashSet<char> Separators = [.. "-=*_~─━═·•▶★☆…▪▸►◆■□▲△"];
    private static readonly HashSet<char> OpeningQuotes = [.. "\"“”‘’「『"];
    private static readonly HashSet<string> Abbreviations =
    [
        "mr", "mrs", "ms", "dr", "prof", "sr", "jr", "vs", "etc", "i.e", "e.g",
        "no", "vol", "ch", "st", "ave", "blvd", "dept", "approx", "corp", "inc",
        "ltd", "fig", "pp", "ed", "eds", "jan", "feb", "mar", "apr", "jun", "jul",
        "aug", "sep", "oct", "nov", "dec", "govt", "univ", "assoc", "est",
    ];

    [GeneratedRegex("[\\.!?…][\"”’」』]?(?=\\s|$)")]
    private static partial Regex Boundary();
    [GeneratedRegex(@"[ᄀ-ᇿ가-힣぀-ヿ一-鿿]")]
    private static partial Regex Cjk();
    [GeneratedRegex("[^a-zA-Z.]")]
    private static partial Regex NotWord();

    /// <summary>Text Fixer: single text.</summary>
    public static LineFixResult Fix(string text, LineFixOptions o, IProgress<int>? progress = null, CancellationToken ct = default) =>
        Run(text, o, bulk: false, progress, ct);

    /// <summary>
    /// Bulk Fixer. v1.x differs from Text Fixer in two ways, both preserved here: every paragraph
    /// is followed by a blank line, and the first line never gets a blank line inserted after it.
    /// </summary>
    public static LineFixResult FixBulk(string text, LineFixOptions o, IProgress<int>? progress = null, CancellationToken ct = default) =>
        Run(text, o, bulk: true, progress, ct);

    private static LineFixResult Run(string text, LineFixOptions o, bool bulk, IProgress<int>? progress, CancellationToken ct)
    {
        var lines = text.Split('\n');
        bool english = (o.Language == LanguageMode.Auto ? DetectLanguage(text) : o.Language) == LanguageMode.English;
        int joined = 0, removed = 0;
        var result = new List<string>(lines.Length);
        var para = new List<string>();

        void EndParagraph()
        {
            if (para.Count == 0) return;
            if (o.JoinBrokenLines) joined += JoinParagraph(para, result, english);
            else result.AddRange(para);
            if (bulk) result.Add("");
            para.Clear();
        }

        int step = Math.Max(1, lines.Length / 50);
        for (int i = 0; i < lines.Length; i++)
        {
            if (i % step == 0)
            {
                ct.ThrowIfCancellationRequested();
                progress?.Report((int)(i * 60L / lines.Length));
            }
            if (Py.IsBlank(lines[i])) { EndParagraph(); result.Add(""); }
            else para.Add(lines[i]);
        }
        EndParagraph();

        if (bulk) TrimEnd(result);
        if (o.CollapseBlankLines) (result, removed) = Collapse(result, o.MaxBlankLines);
        if (!bulk) Trim(result);
        progress?.Report(70);

        if (o.BlankLineAfterSentence)
        {
            result = SeparateSentences(result, startsAfterBlank: bulk);
            if (!bulk) Trim(result);
        }
        if (o.SplitLongLines) result = SplitAll(result, o.MaxLineLength);
        if (bulk || o.SplitLongLines) Trim(result);
        progress?.Report(100);
        return new(string.Join('\n', result), joined, removed, lines.Length, result.Count);
    }

    private static int JoinParagraph(List<string> para, List<string> output, bool english)
    {
        int joined = 0;
        // Built in pieces: repeated string concatenation is quadratic on long paragraphs.
        var line = new StringBuilder(para[0]);
        string tail = para[0];   // the end of the line so far, always including its whole last word
        for (int i = 1; i < para.Count; i++)
        {
            string next = para[i];
            if (IsSeparatorLine(next) || IsSeparatorLine(line, tail) || EndsSentence(tail, english))
            {
                output.Add(line.ToString());
                line.Clear().Append(next);
                tail = next;
                continue;
            }
            joined++;
            next = Py.LStrip(next);
            while (Py.IsSpace(line[^1])) line.Length--;
            if (english && line[^1] == '-' && char.IsLower(next[0])) line.Length--;
            else if (!RunsOn(line[^1], next[0])) line.Append(' ');
            int from = line.Length;
            line.Append(next);
            while (from > 0 && !Py.IsSpace(line[from - 1])) from--;
            tail = line.ToString(from, line.Length - from);
        }
        output.Add(line.ToString());
        return joined;
    }

    /// <summary>Japanese and Chinese are written without spaces, so their lines are joined without one.</summary>
    private static bool RunsOn(char a, char b)
    {
        static bool Wide(char c) => c is >= '\u3001' and <= '\u30FF' or >= '\u3400' and <= '\u9FFF' or >= '\uF900' and <= '\uFAFF' or >= '\uFF01' and <= '\uFF9F';
        static bool Mark(char c) => c is '“' or '”' or '‘' or '’' or '…' or '—';
        return Wide(a) && (Wide(b) || Mark(b)) || Mark(a) && Wide(b);
    }

    private static bool IsSeparatorLine(StringBuilder line, string tail)
    {
        if (line.Length == tail.Length) return IsSeparatorLine(tail);
        return tail.All(c => Py.IsSpace(c) || Separators.Contains(c)) && IsSeparatorLine(line.ToString());
    }

    private static bool EndsSentence(string line, bool english)
    {
        var s = Py.RStrip(line);
        return SentenceEnd.Contains(s[^1]) && !(english && s[^1] == '.' && IsAbbreviation(s));
    }

    public static LanguageMode DetectLanguage(string text)
    {
        var sample = Py.Head(text, 3000);
        int total = Py.Len(sample.Replace(" ", "").Replace("\n", ""));
        if (total == 0) return LanguageMode.Korean;
        return (double)Cjk().Count(sample) / total > 0.1 ? LanguageMode.Korean : LanguageMode.English;
    }

    public static bool IsAbbreviation(string line)
    {
        var s = Py.RStrip(line);
        int i = s.Length;
        while (i > 0 && !Py.IsSpace(s[i - 1])) i--;
        var word = NotWord().Replace(s[i..], "").ToLowerInvariant();
        return Abbreviations.Contains(word.TrimEnd('.')) || (word.Length == 2 && word[1] == '.');
    }

    public static bool IsSeparatorLine(string line)
    {
        var s = Py.Strip(line);
        return s.Length >= 3 && s.All(c => c == ' ' || Separators.Contains(c));
    }

    /// <summary>Splits at sentence boundaries, then regroups short sentences up to maxChars.</summary>
    public static IReadOnlyList<string> SplitLongLine(string line, int maxChars)
    {
        if (Py.Len(line) <= maxChars) return [line];
        var segments = new List<string>();
        int start = 0;
        foreach (var m in Boundary().EnumerateMatches(line))
        {
            int end = m.Index + m.Length;
            if (end > start && Py.Strip(line[start..end]) is { Length: > 0 } seg) segments.Add(seg);
            start = end;
            while (start < line.Length && line[start] == ' ') start++;
        }
        if (start < line.Length && Py.Strip(line[start..]) is { Length: > 0 } rest) segments.Add(rest);
        if (segments.Count == 0) return [line];

        var groups = new List<string>();
        var current = new List<string>();
        int length = 0;
        foreach (var seg in segments)
        {
            int n = Py.Len(seg);
            if (current.Count > 0 && length + n > maxChars)
            {
                groups.Add(string.Join(' ', current));
                current.Clear();
                length = 0;
            }
            current.Add(seg);
            length += n;
        }
        groups.Add(string.Join(' ', current));
        return groups;
    }

    private static List<string> SplitAll(List<string> lines, int max)
    {
        var output = new List<string>(lines.Count);
        foreach (var line in lines)
        {
            if (Py.IsBlank(line)) { output.Add(line); continue; }
            var parts = SplitLongLine(line, max);
            for (int j = 0; j < parts.Count; j++)
            {
                if (j > 0) output.Add("");
                output.Add(parts[j]);
            }
        }
        return output;
    }

    private static (List<string>, int) Collapse(List<string> lines, int max)
    {
        var output = new List<string>(lines.Count);
        int run = 0, removed = 0;
        foreach (var line in lines)
        {
            if (!Py.IsBlank(line)) { run = 0; output.Add(line); }
            else if (++run <= max) output.Add("");
            else removed++;
        }
        return (output, removed);
    }

    private static List<string> SeparateSentences(List<string> lines, bool startsAfterBlank)
    {
        var output = new List<string>(lines.Count);
        bool prevBlank = startsAfterBlank;
        for (int i = 0; i < lines.Count; i++)
        {
            output.Add(lines[i]);
            bool blank = Py.IsBlank(lines[i]);
            if (!blank && !prevBlank && i < lines.Count - 1 && !Py.IsBlank(lines[i + 1])
                && (SentenceEnd.Contains(Py.RStrip(lines[i])[^1]) || OpeningQuotes.Contains(Py.LStrip(lines[i + 1])[0])))
                output.Add("");
            prevBlank = blank;
        }
        return output;
    }

    private static void Trim(List<string> lines)
    {
        int lead = 0;
        while (lead < lines.Count && Py.IsBlank(lines[lead])) lead++;
        lines.RemoveRange(0, lead);
        TrimEnd(lines);
    }

    private static void TrimEnd(List<string> lines)
    {
        int n = lines.Count;
        while (n > 0 && Py.IsBlank(lines[n - 1])) n--;
        lines.RemoveRange(n, lines.Count - n);
    }
}
