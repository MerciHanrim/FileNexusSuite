using System.ComponentModel;
using FileNexus.Core;

namespace FileNexus.App;

/// <summary>A file with the name it is going to get.</summary>
public sealed class RenameRow(string path) : FileRow(path), INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public string NewName { get; private set; } = "";
    /// <summary>Why the new name is not possible.</summary>
    public string? Problem { get; private set; }
    /// <summary>Already has its new name.</summary>
    public bool IsDone { get; init; }
    public bool IsSame => NewName == Name;
    public string Text => IsDone ? Loc.Tr("TagEditorPanel", Loc.Finished) : NewName;
    public override string Caption => IsDone ? $"{Name}, {Text}" : IsSame || NewName.Length == 0 ? Name : $"{Name} → {NewName} {Problem}".TrimEnd();

    public void Show(string name, string? problem)
    {
        if (name == NewName && problem == Problem) return;
        (NewName, Problem) = (name, problem);
        PropertyChanged?.Invoke(this, new(null));
    }

    public static string Explain(SkipReason reason) => Loc.Tr("", reason switch
    {
        SkipReason.SameTarget => Loc.NamedTwice, SkipReason.TargetExists => Loc.NameTaken, _ => Loc.InvalidName,
    });
}
