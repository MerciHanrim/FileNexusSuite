using System.Windows.Controls;

namespace FileNexus.App;

/// <summary>Heading of a group.</summary>
public sealed record GroupLine(string Folder, string Note)
{
    public bool IsGroup => true;
    public string Name { get; } = System.IO.Path.GetFileName(Folder) is { Length: > 0 } name ? name : Folder;
    /// <summary>What screen readers say.</summary>
    public string Caption => Folder + " " + Note.Trim();
}

/// <summary>A file or folder with its new name.</summary>
/// <param name="IsPending">There is no preview yet; the new name holds a hint instead.</param>
/// <param name="Problem">Why the new name is not possible.</param>
public sealed record ItemLine(string Path, string NewName, bool IsPending, string? Problem)
{
    public bool IsGroup => false;
    public string OldName { get; } = System.IO.Path.GetFileName(Path);
    public bool IsSame => OldName == NewName;
    public string Caption => IsPending ? OldName : $"{OldName} → {NewName} {Problem}".TrimEnd();
}

/// <summary>Folders with the files or subfolders in them, each with its new name.</summary>
public partial class GroupTable : UserControl
{
    public GroupTable() => InitializeComponent();

    public void SetHeaders(string oldName, string newName) => (OldHeader.Text, NewHeader.Text) = (oldName, newName);

    public void Show(IReadOnlyList<object> lines) => Lines.ItemsSource = lines;

    public void ScrollTo(object line) => Lines.ScrollIntoView(line);
}
