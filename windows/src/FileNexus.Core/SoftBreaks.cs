using System.Text;

namespace FileNexus.Core;

/// <summary>
/// Breaks very long lines for display only. WPF becomes slower with every row of a wrapped line, so a book without
/// any line break would freeze the window. Such a break is a lone \r; real line ends are \n or \r\n.
/// </summary>
public sealed class SoftBreaks
{
    private const int LongLine = 4000, Piece = 2000;

    /// <summary>Position of every \r, and the real line in which each break is.</summary>
    private readonly List<int> _offsets = [], _lines = [];

    /// <summary>Finds the breaks in a displayed text.</summary>
    public SoftBreaks(string shown)
    {
        int line = 0, counted = 0;
        for (int i = shown.IndexOf('\r'); i >= 0; i = shown.IndexOf('\r', i + 1))
        {
            _offsets.Add(i);
            if (i + 1 < shown.Length && shown[i + 1] == '\n') continue;   // editing can bring the two together
            line += shown.AsSpan(counted, i - counted).Count('\n');
            counted = i;
            _lines.Add(line);
        }
    }

    public static string Add(string text)
    {
        text = TextEncodings.NormalizeNewlines(text);
        StringBuilder? shown = null;
        int copied = 0;
        for (int start = 0; start < text.Length;)
        {
            int end = text.IndexOf('\n', start);
            if (end < 0) end = text.Length;
            if (end - start > LongLine)
            {
                shown ??= new(text.Length + text.Length / Piece + 1);
                while (end - start > Piece)
                {
                    start = BreakAt(text, start);
                    shown.Append(text, copied, start - copied).Append('\r');
                    copied = start;
                }
            }
            start = end + 1;
        }
        return shown == null ? text : shown.Append(text, copied, text.Length - copied).ToString();
    }

    /// <summary>After a space if there is one nearby, and never inside a character made of several parts.</summary>
    private static int BreakAt(string text, int start)
    {
        int space = text.LastIndexOf(' ', start + Piece - 1, 300);
        if (space >= 0) return space + 1;
        int at = start + Piece - 100;
        while (at < start + Piece)
        {
            int next = at + System.Globalization.StringInfo.GetNextTextElementLength(text, at);
            if (next - at == 1 && !char.IsSurrogate(text[at]) && !char.IsSurrogate(text[next])) return next;
            at = next;
        }
        return start + Piece;
    }

    /// <summary>The real text, with \n at the line ends.</summary>
    public static string Remove(string shown) => shown.Replace("\r", "");

    /// <summary>Position in the displayed text of a position in the real one.</summary>
    public int ShownOffset(int offset) => offset + CountBelow(_offsets.Count, i => _offsets[i] - i <= offset);

    /// <summary>First displayed line of a real line; both from 0.</summary>
    public int ShownLine(int line) => line + CountBelow(_lines.Count, i => _lines[i] < line);

    /// <summary>The real line that a displayed line belongs to.</summary>
    public int RealLine(int shownLine) => shownLine - CountBelow(_lines.Count, i => _lines[i] + i < shownLine);

    private static int CountBelow(int high, Func<int, bool> below)
    {
        int low = 0;
        while (low < high)
        {
            int mid = (low + high) / 2;
            if (below(mid)) low = mid + 1; else high = mid;
        }
        return low;
    }
}
