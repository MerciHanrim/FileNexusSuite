using FileNexus.Core;

namespace FileNexus.App;

/// <summary>A file in Bulk Fixer with what has become of it.</summary>
public sealed class BulkRow(string path) : WorkRow<BulkFile>(path)
{
    public override string State => Result == null ? "" : Result.Outcome switch { BulkOutcome.Fixed => "good", BulkOutcome.Failed => "bad", _ => "caution" };
    public override string Status => Result?.Outcome switch
    {
        null => T(Loc.Waiting),
        BulkOutcome.Fixed => "✓ " + T(Loc.Finished),
        BulkOutcome.Damaged => "! " + Damage,
        BulkOutcome.Skipped => "! " + T("Skipped"),
        _ => "✕ " + T(Loc.NotDone),
    };
    public override string? Tip => Result?.Outcome switch
    {
        BulkOutcome.Failed => Reason(Result),
        BulkOutcome.Skipped => $"{Damage} ({Result.Encoding})",
        _ => Result?.Saved,
    };
    private string Damage => T(Loc.CharactersLost, $"{Result!.Damaged:N0}");

    public static string Reason(BulkFile f) => f.Error ?? Loc.Tr("BulkFixerWorker", "Cannot read file with supported encodings");
    private static string T(string source, params object[] args) => Loc.Tr("BulkFixerPanel", source, args);
}
