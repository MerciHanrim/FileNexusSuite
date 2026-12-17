using System.Globalization;
using System.Windows.Media;
using FileNexus.Core;

namespace FileNexus.App;

/// <summary>File list line with its detected encoding.</summary>
public sealed class MergeRow(MergeFile file) : FileRow(file.Path)
{
    public MergeFile File { get; } = file;
    public override string Caption => $"{Name}, {Badge}";
    public string Badge => Look(File.Encoding).Label;
    public Brush BadgeLine => Look(File.Encoding).Line;
    public Brush BadgeFill => Look(File.Encoding).Fill;

    public string Confidence => File.IsDocument || File.Confidence <= 0 ? "" : (File.Confidence * 100).ToString("F0", CultureInfo.InvariantCulture) + "%";
    public Brush ConfidenceColor => File.Confidence switch { >= 0.9 => Green, >= 0.7 => Yellow, >= 0.5 => Orange, _ => Red };

    private static readonly Brush Green = Solid("#4CAF50"), Yellow = Solid("#F1C40F"), Orange = Solid("#E67E22"), Red = Solid("#E74C3C");

    private sealed record BadgeLook(string Label, Brush Line, Brush Fill);
    private static BadgeLook Make(string label, string color) => new(label, Solid(color), Solid("#37" + color[1..]));

    private static readonly Dictionary<string, BadgeLook> Looks = new()
    {
        ["utf-8"] = Make("UTF-8", "#4CAF50"), ["utf-8-sig"] = Make("UTF-8 BOM", "#009688"),
        ["euc-kr"] = Make("EUC-KR", "#E67E22"), ["cp949"] = Make("CP949", "#E67E22"), ["utf-16"] = Make("UTF-16", "#3498DB"),
        ["shift_jis"] = Make("Shift-JIS", "#E91E63"), ["gbk"] = Make("GBK", "#F1C40F"), ["big5"] = Make("Big5", "#00BCD4"),
        ["docx"] = Make("DOCX", "#2980B9"), ["pdf"] = Make("PDF", "#E74C3C"), ["xlsx"] = Make("XLSX", "#27AE60"), ["hwpx"] = Make("HWPX", "#9B59B6"),
    };

    private static BadgeLook Look(string encoding)
    {
        var key = encoding.ToLowerInvariant();
        if (!Looks.TryGetValue(key, out var look)) Looks[key] = look = Make(encoding.ToUpperInvariant(), "#9B59B6");
        return look;
    }

    private static Brush Solid(string color)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        b.Freeze();
        return b;
    }
}
