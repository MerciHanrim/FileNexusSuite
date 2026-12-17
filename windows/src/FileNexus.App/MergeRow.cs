using System.Windows.Media;
using FileNexus.Core;

namespace FileNexus.App;

/// <summary>File list line with its detected encoding.</summary>
public sealed class MergeRow(MergeFile file) : FileRow(file.Path)
{
    public MergeFile File { get; } = file;
    public override string Caption => $"{Name}, {Kind}";
    public string Kind => Look.Label;
    public Brush Color => Look.Color;

    /// <summary>How sure the detection is. A document says itself how it is to be read.</summary>
    public string Confidence => Known ? $"{File.Confidence * 100:F0}%" : "";
    public bool Doubtful => Known && File.Confidence < 0.7;
    public string? Tip => Known ? Loc.Tr("TextMergerPanel", Loc.Detected, Kind, Confidence) : null;
    private bool Known => !File.IsDocument && File.Confidence > 0;

    private static readonly Dictionary<string, (string Label, Brush Color)> Looks = new()
    {
        ["utf-8"] = Make("UTF-8", "#4CAF50"), ["utf-8-sig"] = Make("UTF-8 BOM", "#009688"),
        ["euc-kr"] = Make("EUC-KR", "#E67E22"), ["cp949"] = Make("CP949", "#E67E22"), ["utf-16"] = Make("UTF-16", "#3498DB"),
        ["shift_jis"] = Make("Shift-JIS", "#E91E63"), ["gbk"] = Make("GBK", "#F1C40F"), ["big5"] = Make("Big5", "#00BCD4"),
        ["docx"] = Make("DOCX", "#2980B9"), ["pdf"] = Make("PDF", "#E74C3C"), ["xlsx"] = Make("XLSX", "#27AE60"), ["hwpx"] = Make("HWPX", "#9B59B6"),
    };

    private (string Label, Brush Color) Look
    {
        get
        {
            var key = File.Encoding.ToLowerInvariant();
            // the list is read on the window's thread only
            if (!Looks.TryGetValue(key, out var look)) Looks[key] = look = Make(File.Encoding.ToUpperInvariant().Replace("WINDOWS-", "CP"), "#9B59B6");
            return look;
        }
    }

    private static (string, Brush) Make(string label, string color)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        b.Freeze();
        return (label, b);
    }
}
