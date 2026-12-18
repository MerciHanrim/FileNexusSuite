namespace FileNexus.App;

/// <summary>A file of a workflow. It says how far the file has come: through the first step, or through all of them.</summary>
public sealed class FlowRow(string path) : WorkRow(path)
{
    private string _state = "";
    private string? _label, _tip;

    public override string State => _state;
    public override string Status => _state switch
    {
        "" => Loc.Tr("", Loc.Waiting),
        "good" => "✓ " + (_label ?? Loc.Tr("", Loc.Finished)),
        _ => "✕ " + Loc.Tr("", Loc.NotDone),
    };
    public override string? Tip => _tip;

    /// <param name="label">What was finished, if not everything.</param>
    public void Set(string state, string? label = null, string? tip = null)
    {
        (_state, _label, _tip) = (state, label, tip);
        if (Percent != null) Percent = null; else Refresh();
    }
}
