using System.Globalization;
using System.Text.RegularExpressions;

namespace FileNexus.Core;

public enum TagPosition { Front, Back, Both }

public readonly record struct RenamePair(string Path, string NewName);

/// <summary>Filename rules behind Tag Editor and Batch Renamer. Nothing here touches the disk.</summary>
public static partial class NameRules
{
    [GeneratedRegex(@"\d[\d.\-~]*")] private static partial Regex NumberRun();
    [GeneratedRegex(@"\d+")] private static partial Regex Digits();
    [GeneratedRegex(@"^\s*\[+[^\]]+\]+\s*")] private static partial Regex FrontTag();
    [GeneratedRegex(@"\s*\[+[^\]]+\]+\s*$")] private static partial Regex BackTag();
    [GeneratedRegex(@"^(?:\d{4}-\d{2}-\d{2}|\d{2}-\d{2})\z")] private static partial Regex PureDate();
    [GeneratedRegex(@"(?<![0-9\-])0+(\d)")] private static partial Regex LeadingZeros();

    // ── Tag Editor ───────────────────────────────────────────────
    // Each rule returns null when the name would not change.

    public static string? RemoveTag(string fileName, TagPosition position = TagPosition.Front, string? tag = null)
    {
        var (name, ext) = Py.SplitExt(fileName);
        if (!string.IsNullOrEmpty(tag))
            name = Regex.Replace(name, @"\s*\[+" + Regex.Escape(Py.Strip(tag)) + @"\]+\s*", " ");
        else
        {
            if (position is TagPosition.Front or TagPosition.Both) name = RemoveAll(FrontTag(), name);
            if (position is TagPosition.Back or TagPosition.Both) name = RemoveAll(BackTag(), name);
        }
        name = Py.Strip(name);
        return name.Length == 0 ? null : Changed(fileName, name + ext);
    }

    private static string RemoveAll(Regex rx, string s)
    {
        while (true)
        {
            var next = rx.Replace(s, "");
            if (next == s) return s;
            s = next;
        }
    }

    public static string? AddTag(string fileName, string tag, string format = "[{tag}]", TagPosition position = TagPosition.Front,
        bool skipExisting = true, bool spaceAfter = true, bool spaceBefore = true)
    {
        var (name, ext) = Py.SplitExt(fileName);
        var full = format.Replace("{tag}", tag);
        if (skipExisting && name.Contains(full, StringComparison.Ordinal)) return null;
        name = position == TagPosition.Front
            ? full + (spaceAfter ? " " : "") + name
            : name + (spaceBefore ? " " : "") + full;
        return Changed(fileName, Py.Strip(name) + ext);
    }

    /// <summary>Adds several tags so that they read in the given order.</summary>
    /// <param name="replaceExisting">First removes the tags standing on that side, and the new tags wherever they are.</param>
    public static string? AddTags(string fileName, IReadOnlyList<string> tags, string format = "[{tag}]", TagPosition position = TagPosition.Front,
        bool skipExisting = true, bool replaceExisting = false, bool spaceAfter = true, bool spaceBefore = true)
    {
        var (stem, ext) = Py.SplitExt(fileName);
        var all = tags.Select(t => format.Replace("{tag}", t)).ToList();
        if (skipExisting && all.All(t => stem.Contains(t, StringComparison.Ordinal))) return null;
        if (replaceExisting)
        {
            var tag = $"(?:{AnyTag(format)})";
            stem = RemoveAll(new Regex(position == TagPosition.Front ? @"^\s*" + tag + @"\s*" : @"\s*" + tag + @"\s*$"), stem);
            foreach (var t in all) stem = Regex.Replace(stem, @"\s*" + Regex.Escape(t) + @"\s*", " ");
            stem = Py.Strip(stem);
        }
        var name = stem + ext;
        if (stem.Length == 0)
        {
            // the name was nothing but tags, so the new ones become the name
            name = string.Join(spaceAfter || spaceBefore ? " " : "", all) + ext;
            return Changed(fileName, name);
        }
        foreach (var tag in position == TagPosition.Front ? tags.Reverse() : tags)
            name = AddTag(name, tag, format, position, skipExisting, spaceAfter, spaceBefore) ?? name;
        return Changed(fileName, name);
    }

    /// <summary>Pattern for a tag in square brackets or in the given format, e.g. "(tag)" or "#tag".</summary>
    private static string AnyTag(string format)
    {
        const string brackets = @"\[+[^\]]+\]+";
        int at = format.IndexOf("{tag}", StringComparison.Ordinal);
        if (at <= 0) return brackets;
        var (before, after) = (format[..at].Trim(), format[(at + 5)..].Trim());
        if (before.Length > 0 && after.Length > 0) return $"{brackets}|{Regex.Escape(before)}[^{Regex.Escape(after[..1]).Replace("]", @"\]")}]+{Regex.Escape(after)}";
        // an open end is only clear for hash and at signs; "-01" may belong to the name
        return before is "#" or "@" ? $@"{brackets}|{before}\S+" : brackets;
    }

    public static string? RemoveLeadingZeros(string fileName)
    {
        var (name, ext) = Py.SplitExt(fileName);
        return PureDate().IsMatch(name) ? null : Changed(fileName, LeadingZeros().Replace(name, "$1") + ext);
    }

    private static string? Changed(string before, string after) => before == after ? null : after;

    // ── Batch Renamer ────────────────────────────────────────────

    /// <summary>Folder rename, smart mode: keep only the number, padded to the widest in the group.</summary>
    /// <param name="stripPrefix">null = detect the common prefix; empty = strip nothing.</param>
    public static List<RenamePair> SmartNumbers(IEnumerable<IReadOnlyList<string>> groups, string prefix = "", string suffix = "", string? stripPrefix = null)
    {
        var result = new List<RenamePair>();
        foreach (var group in groups)
        {
            var names = group.Select(BaseName).ToList();
            var strip = stripPrefix ?? CommonPrefix(names);
            var trimmed = names
                .Select(n => n.Length > strip.Length && n.StartsWith(strip, StringComparison.Ordinal) ? n[strip.Length..] : n)
                .ToList();
            int width = AutoWidth(trimmed);
            for (int i = 0; i < group.Count; i++)
                result.Add(new(group[i], prefix + ExtractNumber(trimmed[i], width) + suffix));
        }
        return result;
    }

    /// <summary>Folder rename, sequential mode.</summary>
    /// <param name="digits">null = as wide as the last number needs.</param>
    public static List<RenamePair> Sequential(IReadOnlyList<IReadOnlyList<string>> groups, int start = 1, int? digits = null,
        bool resetPerGroup = false, bool keepName = false, string prefix = "", string suffix = "", string separator = "")
    {
        int total = groups.Sum(g => g.Count);
        int width = digits ?? (total > 0 ? Str(start + total - 1).Length : 1);
        var result = new List<RenamePair>(total);
        foreach (var group in groups)
            for (int i = 0; i < group.Count; i++)
            {
                var num = Str(start + (resetPerGroup ? i : result.Count)).PadLeft(width, '0');
                result.Add(new(group[i], prefix + num + (keepName ? separator + BaseName(group[i]) : "") + suffix));
            }
        return result;
    }

    /// <summary>File rename: folder name (or custom prefix) + separator + number.</summary>
    /// <param name="minDigits">0 = no padding; 1 = automatic; 2 or 3 = at least that many.</param>
    public static List<RenamePair> NumberFiles(IEnumerable<(string Folder, IReadOnlyList<string> Files)> groups,
        int start = 1, int minDigits = 1, string separator = "-", string? customPrefix = null)
    {
        if (separator.Length == 0) separator = "-";
        var result = new List<RenamePair>();
        foreach (var (folder, files) in groups)
        {
            int last = start + files.Count - 1;
            int width = minDigits == 0 ? 1 : Math.Max(minDigits, last > 0 ? Str(last).Length : 1);
            var prefix = string.IsNullOrEmpty(customPrefix) ? BaseName(folder) : customPrefix;
            for (int i = 0; i < files.Count; i++)
                result.Add(new(files[i], prefix + separator + Str(start + i).PadLeft(width, '0') + Py.SplitExt(files[i]).Ext));
        }
        return result;
    }

    public static string ExtractNumber(string name, int width)
    {
        var m = NumberRun().Match(name);
        if (!m.Success) return name;
        var raw = m.Value.TrimEnd('.', '-', '~');
        string Pad(string s) => s.Length > 0 && s.All(char.IsDigit)
            ? Py.ParseInt(s).ToString(CultureInfo.InvariantCulture).PadLeft(width, '0') : s;
        if (raw.Contains('~')) return string.Join('~', raw.Split('~').Select(Pad));
        int cut = raw.IndexOf('-');
        if (cut < 0) cut = raw.IndexOf('.');
        return cut < 0 ? Pad(raw) : Pad(raw[..cut]) + raw[cut..];
    }

    public static int AutoWidth(IEnumerable<string> names)
    {
        var max = names.Select(n => Digits().Match(n)).Where(m => m.Success).Select(m => Py.ParseInt(m.Value)).DefaultIfEmpty().Max();
        return max > 0 ? max.ToString(CultureInfo.InvariantCulture).Length : 1;
    }

    /// <summary>Shared text before the first digit, e.g. "Season " for "Season 1", "Season 2".</summary>
    public static string CommonPrefix(IReadOnlyList<string> names)
    {
        if (names.Count == 0) return "";
        int n = names[0].Length;
        foreach (var name in names)
        {
            int i = 0;
            while (i < n && i < name.Length && name[i] == names[0][i]) i++;
            n = i;
        }
        if (n > 0 && char.IsHighSurrogate(names[0][n - 1])) n--;
        var prefix = names[0][..n];
        var digit = Digits().Match(prefix);
        return digit.Success ? prefix[..digit.Index] : prefix;
    }

    /// <summary>Problems that must be resolved before renaming. <paramref name="existing"/> lists a folder's entries.</summary>
    public static List<string> FindConflicts(IEnumerable<RenamePair> pairs, Func<string, IEnumerable<string>> existing)
    {
        var errors = new List<string>();
        foreach (var group in pairs.GroupBy(p => Path.GetDirectoryName(p.Path) ?? ""))
        {
            var seen = new HashSet<string>();
            foreach (var p in group)
                if (!seen.Add(p.NewName)) errors.Add($"'{p.NewName}'  ← duplicate in batch");
            var taken = existing(group.Key).ToHashSet();
            taken.ExceptWith(group.Select(p => BaseName(p.Path)));
            foreach (var p in group)
                if (taken.Contains(p.NewName)) errors.Add($"'{p.NewName}'  ← conflicts with existing");
        }
        return errors;
    }

    internal static string BaseName(string path) => path[(path.LastIndexOfAny(['\\', '/']) + 1)..];
    private static string Str(int n) => n.ToString(CultureInfo.InvariantCulture);
}

/// <summary>"2" before "10": compares digit runs as numbers, ignoring case.</summary>
public sealed partial class NaturalNameComparer : IComparer<string>
{
    public static readonly NaturalNameComparer Instance = new();

    [GeneratedRegex(@"(\d+)")] private static partial Regex DigitRuns();

    public int Compare(string? x, string? y)
    {
        var a = DigitRuns().Split(NameRules.BaseName(x ?? "").ToLowerInvariant());
        var b = DigitRuns().Split(NameRules.BaseName(y ?? "").ToLowerInvariant());
        for (int i = 0; i < Math.Min(a.Length, b.Length); i++)
        {
            int c = i % 2 == 1 ? Py.ParseInt(a[i]).CompareTo(Py.ParseInt(b[i])) : string.CompareOrdinal(a[i], b[i]);
            if (c != 0) return c;
        }
        return a.Length.CompareTo(b.Length);
    }
}
