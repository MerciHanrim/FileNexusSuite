using System.Globalization;
using System.Numerics;
using System.Text;

namespace FileNexus.Core;

/// <summary>
/// Helpers that reproduce the Python string semantics v1.x relied on,
/// where .NET would otherwise give a slightly different answer.
/// </summary>
internal static class Py
{
    /// <summary>str.isspace: .NET's definition plus U+001C..U+001F.</summary>
    public static bool IsSpace(char c) => char.IsWhiteSpace(c) || c is >= '\x1c' and <= '\x1f';

    public static bool IsBlank(string s)
    {
        foreach (var c in s) if (!IsSpace(c)) return false;
        return true;
    }

    public static string LStrip(string s)
    {
        int i = 0;
        while (i < s.Length && IsSpace(s[i])) i++;
        return s[i..];
    }

    public static string RStrip(string s)
    {
        int n = s.Length;
        while (n > 0 && IsSpace(s[n - 1])) n--;
        return s[..n];
    }

    public static string Strip(string s) => LStrip(RStrip(s));

    /// <summary>len(): counts code points, not UTF-16 units (matters for emoji and rare hanja).</summary>
    public static int Len(string s)
    {
        int n = s.Length;
        for (int i = 1; i < s.Length; i++)
            if (char.IsLowSurrogate(s[i]) && char.IsHighSurrogate(s[i - 1])) n--;
        return n;
    }

    /// <summary>s[:count] in code points.</summary>
    public static string Head(string s, int count)
    {
        int i = 0;
        while (i < s.Length && count-- > 0)
            i += char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]) ? 2 : 1;
        return s[..i];
    }

    /// <summary>os.path.splitext: leading dots are part of the name, and "a." has extension ".".</summary>
    public static (string Root, string Ext) SplitExt(string path)
    {
        int sep = path.LastIndexOfAny(['/', '\\', ':']);
        int dot = path.LastIndexOf('.');
        if (dot > sep)
            for (int i = sep + 1; i < dot; i++)
                if (path[i] != '.') return (path[..dot], path[dot..]);
        return (path, "");
    }

    /// <summary>int(): accepts any Unicode decimal digit and has no size limit.</summary>
    public static BigInteger ParseInt(string digits)
    {
        var sb = new StringBuilder(digits.Length);
        foreach (var c in digits) sb.Append((char)('0' + CharUnicodeInfo.GetDecimalDigitValue(c)));
        return BigInteger.Parse(sb.ToString(), CultureInfo.InvariantCulture);
    }

    /// <summary>repr(float).</summary>
    public static string FloatRepr(double d)
    {
        if (double.IsNaN(d)) return "nan";
        if (double.IsInfinity(d)) return d > 0 ? "inf" : "-inf";
        if (d == 0) return double.IsNegative(d) ? "-0.0" : "0.0";
        // take the shortest round-trip digits, then lay them out the way Python does
        var shortest = Math.Abs(d).ToString("R", CultureInfo.InvariantCulture);
        int e = shortest.IndexOf('E');
        int exp = e < 0 ? 0 : int.Parse(shortest[(e + 1)..], CultureInfo.InvariantCulture);
        var parts = (e < 0 ? shortest : shortest[..e]).Split('.');
        string digits = parts[0] + (parts.Length > 1 ? parts[1] : "");
        exp += parts[0].Length - 1;
        int zeros = digits.Length - digits.TrimStart('0').Length;
        exp -= zeros;
        digits = digits[zeros..].TrimEnd('0');
        bool neg = d < 0;
        string body;
        if (exp is < -4 or >= 16)
            body = digits[..1] + (digits.Length > 1 ? "." + digits[1..] : "")
                 + "e" + (exp < 0 ? "-" : "+") + Math.Abs(exp).ToString("00", CultureInfo.InvariantCulture);
        else if (exp < 0) body = "0." + new string('0', -exp - 1) + digits;
        else if (digits.Length <= exp + 1) body = digits.PadRight(exp + 1, '0') + ".0";
        else body = digits[..(exp + 1)] + "." + digits[(exp + 1)..];
        return (neg ? "-" : "") + body;
    }
}
