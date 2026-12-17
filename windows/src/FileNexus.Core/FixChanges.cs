namespace FileNexus.Core;

public enum FixChangeKind { Joined, Split, BlanksRemoved, BlanksAdded, Unknown }

/// <summary>Lines (from 0) that became other lines. A count of 0 marks the position between two lines.</summary>
public sealed record FixChange(FixChangeKind Kind, int Line, int Count, int ResultLine, int ResultCount);

/// <summary>
/// Finds what <see cref="LineFixer"/> changed. It only moves white space and drops hyphens at line ends,
/// so both texts can be followed character by character, which stays fast for whole books.
/// </summary>
public static class FixChanges
{
    /// <summary>Lines that no change mentions are the same in both texts, in the same order.</summary>
    public static List<FixChange> Find(string original, string result)
    {
        var (a, b) = (original.Split('\n'), result.Split('\n'));
        var changes = new List<FixChange>();
        int i = 0, j = 0;
        while (true)
        {
            int blanksA = BlankRun(a, i), blanksB = BlankRun(b, j);
            if (blanksA > blanksB) changes.Add(new(FixChangeKind.BlanksRemoved, i + blanksB, blanksA - blanksB, j + blanksB, 0));
            if (blanksB > blanksA) changes.Add(new(FixChangeKind.BlanksAdded, i + blanksA, 0, j + blanksA, blanksB - blanksA));
            i += blanksA;
            j += blanksB;
            if (i == a.Length && j == b.Length) return changes;

            var (endA, endB) = (i, j);
            if (i == a.Length || j == b.Length || !Follow(a, b, ref endA, ref endB))
            {
                changes.Add(new(FixChangeKind.Unknown, i, a.Length - i, j, b.Length - j));
                return changes;
            }
            var (countA, countB) = (endA - i + 1, endB - j + 1);
            if (countA > 1) changes.Add(new(FixChangeKind.Joined, i, countA, j, countB));
            else if (countB > 1 || a[i] != b[j]) changes.Add(new(FixChangeKind.Split, i, countA, j, countB));
            i = endA + 1;
            j = endB + 1;
        }
    }

    /// <summary>Goes on from line i and j until both texts end a line at the same character.</summary>
    private static bool Follow(string[] a, string[] b, ref int i, ref int j)
    {
        int x = 0, y = 0;
        while (true)
        {
            while (x < a[i].Length && Py.IsSpace(a[i][x])) x++;
            while (y < b[j].Length && Py.IsSpace(b[j][y])) y++;
            bool endA = x == a[i].Length, endB = y == b[j].Length;
            if (endA && endB) return true;
            if (endA) { if (!NextLine(a, ref i)) return false; x = 0; }
            else if (endB) { if (!NextLine(b, ref j)) return false; y = 0; }
            else if (a[i][x] == b[j][y]) { x++; y++; }
            else if (a[i][x] == '-' && Py.IsBlank(a[i][(x + 1)..])) x++;   // "well-" + "known" became "wellknown"
            else return false;
        }
    }

    private static bool NextLine(string[] lines, ref int i)
    {
        i += 1 + BlankRun(lines, i + 1);
        return i < lines.Length;
    }

    private static int BlankRun(string[] lines, int from)
    {
        int n = from;
        while (n < lines.Length && Py.IsBlank(lines[n])) n++;
        return n - from;
    }

    /// <summary>The line of the other text that belongs to a line of the original (or of the result).</summary>
    public static int Counterpart(IReadOnlyList<FixChange> changes, int line, bool fromResult)
    {
        (int From, int Count, int To, int ToCount) Side(FixChange c) =>
            fromResult ? (c.ResultLine, c.ResultCount, c.Line, c.Count) : (c.Line, c.Count, c.ResultLine, c.ResultCount);

        int low = 0, high = changes.Count;   // last change that starts at or before the line
        while (low < high)
        {
            int mid = (low + high) / 2;
            if (Side(changes[mid]).From <= line) low = mid + 1; else high = mid;
        }
        if (low == 0) return line;
        var (from, count, to, toCount) = Side(changes[low - 1]);
        return line < from + count ? to + Math.Min(line - from, Math.Max(0, toCount - 1)) : to + toCount + line - from - count;
    }
}
