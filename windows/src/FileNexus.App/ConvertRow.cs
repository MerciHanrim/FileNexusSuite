using FileNexus.Core;

namespace FileNexus.App;

/// <summary>A file in Text Converter with what has become of it.</summary>
public sealed class ConvertRow(string path) : WorkRow<ConvertedFile>(path)
{
    public override string State => Result == null ? "" : Result.Saved == null ? "bad" : Result.Lossy ? "caution" : "good";
    public override string Status => State switch
    {
        "" => T(Loc.Waiting),
        "good" => "✓ " + T(Loc.Finished),
        "caution" => "! " + T(Loc.Replaced),
        _ => "✕ " + T(Loc.NotDone),
    };
    public override string? Tip => Result?.Error ?? Result?.Saved;
    private static string T(string source) => Loc.Tr("TextConverterPanel", source);
}
