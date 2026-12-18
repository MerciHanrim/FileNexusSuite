using System.Text;
using UtfUnknown;

namespace FileNexus.Core;

public readonly record struct DetectedEncoding(string Name, double Confidence);

public sealed record DecodeFailure(int BytePosition, string BadBytesHex, int Line, int Column, string Context);

public sealed record TextReadResult(
    string? Text, string Encoding, bool Lossy, int TotalFailures, IReadOnlyList<DecodeFailure> Failures);

public sealed record EncodingCompat(
    bool Lossy, int DistinctBad, int TotalBad, int TotalChars, IReadOnlyList<string> Samples);

/// <summary>Encoding detection, safe reading and save-encoding recommendation.</summary>
public static class TextEncodings
{
    public const int MaxTrackedFailures = 5000;
    private const int SampleSize = 32768;

    static TextEncodings() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>Resolves the encoding names used throughout the app (same names as v1.x).</summary>
    public static Encoding Get(string name, EncoderFallback? enc = null, DecoderFallback? dec = null)
    {
        enc ??= QuestionMark.Instance;
        dec ??= DecoderFallback.ReplacementFallback;
        return name.ToLowerInvariant() switch
        {
            "utf-8" or "utf-8-sig" or "ascii" => Encoding.GetEncoding(65001, enc, dec),
            "utf-16" or "utf-16-le" => Encoding.GetEncoding(1200, enc, dec),
            "utf-16-be" => Encoding.GetEncoding(1201, enc, dec),
            "cp949" => Encoding.GetEncoding(949, enc, dec),
            "euc-kr" => Encoding.GetEncoding(51949, enc, dec),
            "shift_jis" or "shift-jis" or "cp932" => Encoding.GetEncoding(932, enc, dec),
            "gbk" => Encoding.GetEncoding(936, enc, dec),
            "gb18030" => Encoding.GetEncoding(54936, enc, dec),
            "big5" => Encoding.GetEncoding(950, enc, dec),
            "euc-jp" => Encoding.GetEncoding(51932, enc, dec),
            var other => Encoding.GetEncoding(other, enc, dec),
        };
    }

    /// <summary>One "?" for each character. The built-in fallback writes two for an emoji.</summary>
    private sealed class QuestionMark : EncoderFallback
    {
        public static readonly QuestionMark Instance = new();
        public override int MaxCharCount => 1;
        public override EncoderFallbackBuffer CreateFallbackBuffer() => new Buffer();

        private sealed class Buffer : EncoderFallbackBuffer
        {
            private int _left;
            public override int Remaining => _left;
            public override bool Fallback(char c, int index) => Fallback();
            public override bool Fallback(char high, char low, int index) => Fallback();
            private bool Fallback() { _left = 1; return true; }
            public override char GetNextChar() => _left-- > 0 ? '?' : '\0';
            public override bool MovePrevious() => false;
            public override void Reset() => _left = 0;
        }
    }

    // ── Character variants ───────────────────────────────────────

    /// <summary>Kana, circled digits and Cyrillic that Big5 files use but Windows maps to U+F6B1 onwards.</summary>
    private const string Big5Extension =
        "ヾゝゞ々ぁあぃいぅうぇえぉおかがきぎくぐけげこごさざしじすずせぜそぞただちぢっつづてでとどなにぬねのはばぱひびぴふぶぷへべぺほぼぽまみむめもゃやゅゆょよらりるれろゎわゐゑをんァアィイゥウェエォオカガキギクグケゲコゴサザシジスズセゼソゾタダチヂッツヅテデトドナニヌネノハバパヒビピフブプヘベペホボポマミムメモャヤュユョヨラリルレロヮワヰヱヲンヴヵヶДЕЁЖЗИЙКЛМУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя①②③④⑤⑥⑦⑧⑨⑩⑴⑵⑶⑷⑸⑹⑺⑻⑼⑽";
    private const char Big5ExtensionStart = '\uF6B1', Big5ExtensionEnd = '\uF7A9';

    // Look-alikes that share one byte sequence; Windows only accepts the second of each pair when saving.
    private const string ShiftJisVariants = "〜～‖∥−－¢￠£￡¬￢";
    private const string Big5Variants = "•‧､﹑‾¯∼～♁⊕☉⊙／∕＼﹨¥￥¢￠£￡";

    /// <summary>
    /// Windows code pages never reject these bytes. They turn them into invisible control or private-use characters,
    /// which would hide damage from the user. Only Big5 files really use some of these.
    /// </summary>
    private static bool IsStray(char c) => c is (>= '\u0080' and <= '\u009F') or (>= '\uE000' and <= '\uF8FF' and not (>= Big5ExtensionStart and <= Big5ExtensionEnd));

    /// <summary>Double-byte encodings from before Unicode.</summary>
    private static bool IsLegacy(string name) =>
        name is "cp949" or "euc-kr" or "shift_jis" or "shift-jis" or "cp932" or "gbk" or "big5" or "euc-jp";

    private static bool HasStrays(ReadOnlySpan<char> text, string name)
    {
        if (!IsLegacy(name)) return false;
        foreach (var c in text) if (IsStray(c)) return true;
        return false;
    }

    /// <summary>In GBK the byte 0x80 is a euro sign, but in a file of unknown encoding it is more likely damage.</summary>
    private static bool IsUnlikely(ReadOnlySpan<char> text, string name) => name == "gbk" && text.Contains('€');

    private static string AfterDecoding(string text, string name)
    {
        if (name != "big5" || text.AsSpan().IndexOfAnyInRange(Big5ExtensionStart, Big5ExtensionEnd) < 0) return text;
        return string.Create(text.Length, text, static (span, src) =>
        {
            for (int i = 0; i < span.Length; i++)
            {
                int k = src[i] - Big5ExtensionStart;
                span[i] = k >= 0 && k < Big5Extension.Length && Big5Extension[k] != '\0' ? Big5Extension[k] : src[i];
            }
        });
    }

    /// <summary>Replaces characters the code page cannot take with the variant it stores as the same bytes.</summary>
    private static string BeforeEncoding(string text, string name)
    {
        var variants = name switch { "shift_jis" or "shift-jis" => ShiftJisVariants, "big5" => Big5Variants, _ => "" };
        if (variants.Length == 0) return text;
        var sb = new StringBuilder(text);
        for (int i = 0; i < variants.Length; i += 2)
            if (!CanEncode(variants[i], name)) sb.Replace(variants[i], variants[i + 1]);
        if (name == "big5")
            for (int k = 0; k < Big5Extension.Length; k++)
                if (Big5Extension[k] != '\0' && !CanEncode(Big5Extension[k], name)) sb.Replace(Big5Extension[k], (char)(Big5ExtensionStart + k));
        return sb.ToString();
    }

    private static bool CanEncode(char c, string name)
    {
        var enc = Get(name);
        return enc.GetString(enc.GetBytes([c])) is [var back] && back == c;
    }

    /// <summary>Encodes text for saving; characters the encoding lacks become '?'.</summary>
    public static byte[] Encode(string text, string name)
    {
        name = name.ToLowerInvariant();
        var enc = Get(name);
        var body = enc.GetBytes(BeforeEncoding(text, name));
        return name is "utf-8-sig" or "utf-16" ? [.. enc.GetPreamble(), .. body] : body;
    }

    // ── Detection ────────────────────────────────────────────────

    /// <summary>
    /// The encoding to read all of a file with. The detection looks at the start only: a file that begins with plain
    /// letters and has Korean further down would be taken for UTF-8 and read as broken characters.
    /// </summary>
    public static DetectedEncoding DetectWhole(string path)
    {
        var start = Detect(path);
        try { if (new FileInfo(path).Length <= SampleSize) return start; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return start; }
        var whole = ReadSafe(path);
        return whole.Text == null || whole.Lossy || whole.Encoding == start.Name ? start : new(whole.Encoding, 0.5);
    }

    public static DetectedEncoding Detect(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var buf = new byte[SampleSize];
            int n = fs.ReadAtLeast(buf, SampleSize, throwOnEndOfStream: false);
            return Detect(buf.AsSpan(0, n).ToArray());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new("utf-8", 0.0);
        }
    }

    public static DetectedEncoding Detect(byte[] raw)
    {
        if (raw is [0xEF, 0xBB, 0xBF, ..]) return new("utf-8-sig", 1.0);
        if (raw is [0xFF, 0xFE, ..] or [0xFE, 0xFF, ..]) return new("utf-16", 1.0);
        if (raw.Length == 0) return new("utf-8", 0.7);

        // Valid UTF-8 is practically never anything else, so test it before guessing.
        if (DecodesCleanly(raw, "utf-8"))
            return new("utf-8", raw.All(b => b < 0x80) ? 1.0 : 0.99);
        if (IsDamagedUtf8(raw)) return new("utf-8", 0.7);

        var best = CharsetDetector.DetectFromBytes(raw).Detected;
        if (best?.EncodingName is { } found)
        {
            var name = Normalize(found);
            double conf = best.Confidence;
            bool cjk = name is "gbk" or "big5" or "shift_jis" or "euc-jp";
            if ((conf >= 0.7 || (conf >= 0.5 && cjk)) && DecodesCleanly(raw, name)) return new(name, conf);
        }
        foreach (var name in new[] { "cp949", "shift_jis", "gbk", "big5" })
            if (DecodesCleanly(raw, name, guess: true)) return new(name, 0.7);
        return new("cp949", 0.0);
    }

    /// <summary>
    /// Hardly any character of another encoding happens to be valid UTF-8. A file with at least ten valid ones
    /// for each bad byte is therefore UTF-8 with some damage, and guessing on would garble all of it.
    /// </summary>
    private static bool IsDamagedUtf8(ReadOnlySpan<byte> raw)
    {
        int good = 0, bad = 0;
        while (raw.Length > 0)
        {
            bool ok = Rune.DecodeFromUtf8(raw, out var rune, out int used) == System.Buffers.OperationStatus.Done;
            if (!ok) bad++;
            else if (!rune.IsAscii) good++;
            raw = raw[used..];
        }
        return good >= bad * 10 && good > 0;
    }

    private static string Normalize(string detected) => detected.ToLowerInvariant() switch
    {
        "ascii" or "us-ascii" or "utf-8" => "utf-8",
        "euc-kr" or "cp949" or "ks_c_5601-1987" or "uhc" => "cp949",
        "utf-16le" or "utf-16be" or "utf-16" => "utf-16",
        "gb18030" or "gb2312" or "gbk" or "hz-gb-2312" => "gbk",
        "shift-jis" or "shift_jis" or "cp932" => "shift_jis",
        var other => other,
    };

    /// <summary>
    /// Strict decode of a sample. A character cut in half by the sample boundary
    /// does not count as an error (v1.x treated it as one).
    /// </summary>
    /// <param name="guess">Nothing points to this encoding yet.</param>
    private static bool DecodesCleanly(byte[] raw, string name, bool guess = false)
    {
        try
        {
            var dec = Get(name, null, DecoderFallback.ExceptionFallback).GetDecoder();
            var text = new char[raw.Length + 1];
            int n = dec.GetChars(raw, 0, raw.Length, text, 0, flush: raw.Length < SampleSize);
            return !HasStrays(text.AsSpan(0, n), name) && !(guess && IsUnlikely(text.AsSpan(0, n), name));
        }
        catch (Exception e) when (e is DecoderFallbackException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    // ── Reading ──────────────────────────────────────────────────

    /// <summary>Python text mode: every line ending becomes \n.</summary>
    public static string NormalizeNewlines(string s) =>
        s.Contains('\r') ? s.Replace("\r\n", "\n").Replace('\r', '\n') : s;

    /// <summary>Reads text with a known encoding, replacing undecodable bytes.</summary>
    public static string ReadText(string path, string encoding) =>
        NormalizeNewlines(Decode(File.ReadAllBytes(path), encoding, null));

    private static string Decode(byte[] raw, string name, DecoderFallback? fallback)
    {
        int skip = 0;
        name = name.ToLowerInvariant();
        if (name == "utf-8-sig" && raw is [0xEF, 0xBB, 0xBF, ..]) skip = 3;
        if (name == "utf-16" && raw is [0xFF, 0xFE, ..]) skip = 2;
        if (name == "utf-16" && raw is [0xFE, 0xFF, ..]) { skip = 2; name = "utf-16-be"; }
        if (IsLegacy(name))
        {
            // strict first: it is fast, and nearly every file is intact
            string? intact = null;
            try { intact = Get(name, null, DecoderFallback.ExceptionFallback).GetString(raw); }
            catch (DecoderFallbackException) when (fallback == null) { }
            if (intact != null && !HasStrays(intact, name)) return AfterDecoding(intact, name);
            if (fallback != null) throw new DecoderFallbackException();
            return AfterDecoding(DecodeLegacy(raw, name, null, out _), name);
        }
        var text = Get(name, null, fallback).GetString(raw, skip, raw.Length - skip);
        return AfterDecoding(text, name);
    }

    /// <summary>
    /// Tries the detected encoding and then the usual suspects strictly; if none fits,
    /// decodes with replacement and reports where the damage is.
    /// </summary>
    public static TextReadResult ReadSafe(string path)
    {
        var detected = Detect(path).Name;
        byte[] raw;
        try { raw = File.ReadAllBytes(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new(null, detected, false, 0, []);
        }
        foreach (var name in new[] { detected, "utf-8-sig", "utf-8", "cp949", "euc-kr", "shift_jis", "gbk", "big5" })
        {
            try
            {
                var decoded = Decode(raw, name, DecoderFallback.ExceptionFallback);
                if (name == detected || !IsUnlikely(decoded, name)) return new(NormalizeNewlines(decoded), name, false, 0, []);
            }
            catch (Exception e) when (e is DecoderFallbackException or ArgumentException or NotSupportedException) { }
        }
        var (text, failures, total) = DecodeTracked(raw, detected);
        return new(NormalizeNewlines(text), detected, true, total, failures);
    }

    public static (string Text, IReadOnlyList<DecodeFailure> Failures, int Total) DecodeTracked(byte[] raw, string name)
    {
        name = name.ToLowerInvariant();
        // as in Decode: the mark is no text, and it tells which way round UTF-16 is
        int skip = 0;
        if (name == "utf-8-sig" && raw is [0xEF, 0xBB, 0xBF, ..]) skip = 3;
        if (name == "utf-16" && raw is [0xFF, 0xFE, ..]) skip = 2;
        if (name == "utf-16" && raw is [0xFE, 0xFF, ..]) { skip = 2; name = "utf-16-be"; }
        var tracker = new TrackingFallback();
        var text = IsLegacy(name) ? DecodeLegacy(raw, name, tracker.Hits, out tracker.Count) : Get(name, null, tracker).GetString(raw, skip, raw.Length - skip);
        text = AfterDecoding(text, name);
        if (tracker.Count == 0) return (text, [], 0);

        var failures = new List<DecodeFailure>(tracker.Hits.Count);
        int line = 1, lineStart = -1, scan = 0, hit = 0;
        for (; scan < text.Length && hit < tracker.Hits.Count; scan++)
        {
            if (text[scan] == '\n') { line++; lineStart = scan; continue; }
            if (text[scan] != '\uFFFD') continue;
            var (pos, bytes) = tracker.Hits[hit++];
            int from = Math.Max(0, scan - 20), to = Math.Min(text.Length, scan + 21);
            var ctx = text[from..to].Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
            failures.Add(new(pos + skip, string.Join(' ', bytes.Select(b => $"0x{b:X2}")), line, scan - lineStart, ctx));
        }
        return (text, failures, tracker.Count);
    }

    /// <summary>
    /// Decodes a damaged file in a legacy encoding. Only the byte that makes no sense is replaced.
    /// The Windows decoder also drops the byte after it, which may be a perfectly good character or a line break.
    /// </summary>
    private static string DecodeLegacy(ReadOnlySpan<byte> raw, string name, List<(int, byte[])>? hits, out int damaged)
    {
        var encoding = Get(name, null, new DecoderReplacementFallback("\0"));
        var text = new StringBuilder(raw.Length);
        Span<char> chars = stackalloc char[8];
        damaged = 0;
        for (int i = 0; i < raw.Length;)
        {
            int length = raw[i] < 0x80 ? 1 : 0;
            if (length == 1) text.Append((char)raw[i]);
            for (int n = 1; length == 0 && n <= Math.Min(name == "euc-jp" ? 3 : 2, raw.Length - i); n++)
                if (encoding.GetChars(raw.Slice(i, n), chars) == 1 && chars[0] != '\0' && !IsStray(chars[0]))
                {
                    text.Append(chars[0]);
                    length = n;
                }
            if (length == 0)
            {
                text.Append('\uFFFD');
                if (hits?.Count < MaxTrackedFailures) hits.Add((i, [raw[i]]));
                damaged++;
                length = 1;
            }
            i += length;
        }
        return text.ToString();
    }

    private sealed class TrackingFallback : DecoderFallback
    {
        public readonly List<(int, byte[])> Hits = [];
        public int Count;
        public override int MaxCharCount => 1;

        // GetString decodes twice (count, then convert); only the last pass may be kept
        public override DecoderFallbackBuffer CreateFallbackBuffer() { Reset(); return new Buffer(this); }
        private void Reset() { Hits.Clear(); Count = 0; }

        private sealed class Buffer(TrackingFallback owner) : DecoderFallbackBuffer
        {
            private int _left;
            private int _lastIndex = -1;
            public override int Remaining => _left;
            public override bool Fallback(byte[] bytes, int index)
            {
                if (index <= _lastIndex) owner.Reset();   // same buffer reused for the second pass
                _lastIndex = index;
                owner.Count++;
                if (owner.Hits.Count < MaxTrackedFailures) owner.Hits.Add((index, (byte[])bytes.Clone()));
                _left = 1;
                return true;
            }
            public override char GetNextChar() => _left-- > 0 ? '\uFFFD' : '\0';
            public override bool MovePrevious() => false;
            public override void Reset() => _left = 0;
        }
    }

    // ── Saving ───────────────────────────────────────────────────

    /// <summary>Which characters would be lost when saving text in the given encoding.</summary>
    public static EncodingCompat CheckCompat(string text, string name)
    {
        int total = Py.Len(text);
        if (name.StartsWith("utf-", StringComparison.OrdinalIgnoreCase)) return new(false, 0, 0, total, []);
        name = name.ToLowerInvariant();
        var known = new Dictionary<Rune, bool>();
        var samples = new List<string>();
        int distinct = 0, bad = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            if (!known.TryGetValue(rune, out var ok))
            {
                var s = rune.ToString();
                // round-trip check: code pages may silently map to a look-alike
                known[rune] = ok = Get(name).GetString(Get(name).GetBytes(s)) == s
                                   || BeforeEncoding(s, name) != s;
                if (!ok) { distinct++; if (samples.Count < 5) samples.Add(s); }
            }
            if (!ok) bad++;
        }
        return new(distinct > 0, distinct, bad, total, samples);
    }

    private static readonly Dictionary<string, string> Recommendable = new()
    {
        ["cp949"] = "CP949", ["euc-kr"] = "EUC-KR", ["shift_jis"] = "Shift-JIS", ["gbk"] = "GBK", ["big5"] = "Big5",
    };

    /// <summary>
    /// Recommends a legacy encoding only when every text file confidently shares it; otherwise UTF-8.
    /// Document formats (DOCX, PDF, XLSX, HWPX) must not be passed in.
    /// </summary>
    public static string RecommendSaveEncoding(IReadOnlyCollection<DetectedEncoding> textFiles)
    {
        var names = textFiles.Select(f => f.Name.ToLowerInvariant()).Distinct().ToList();
        return names.Count == 1 && Recommendable.TryGetValue(names[0], out var key)
               && textFiles.All(f => f.Confidence >= 0.7) ? key : "UTF-8";
    }
}
