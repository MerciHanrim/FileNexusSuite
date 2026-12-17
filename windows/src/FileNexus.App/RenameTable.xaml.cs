using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using FileNexus.Core;

namespace FileNexus.App;

/// <summary>One line of a rename preview.</summary>
public sealed class RenameRow(RenamePair pair)
{
    public string Folder { get; } = Path.GetDirectoryName(pair.Path) ?? "";
    public string OldName { get; } = Path.GetFileName(pair.Path);
    public string NewName { get; } = pair.NewName;
    /// <summary>What screen readers say.</summary>
    public string Caption => $"{OldName} → {NewName}";
}

/// <summary>Preview of pending renames: folder, old name, new name.</summary>
public partial class RenameTable : UserControl
{
    public RenameTable() => InitializeComponent();

    public static readonly DependencyProperty FolderWidthProperty = DependencyProperty.Register(nameof(FolderWidth), typeof(double), typeof(RenameTable), new PropertyMetadata(120.0));
    public double FolderWidth { get => (double)GetValue(FolderWidthProperty); set => SetValue(FolderWidthProperty, value); }

    public void SetHeaders(string folder, string oldName, string newName) => (FolderHeader.Text, OldHeader.Text, NewHeader.Text) = (folder, oldName, newName);

    public void Show(IEnumerable<RenamePair> renames) => Preview.ItemsSource = renames.Select(r => new RenameRow(r)).ToList();

    private void ResizeFolderColumn(object sender, DragDeltaEventArgs e) =>
        FolderWidth = Math.Clamp(FolderWidth + e.HorizontalChange, 50, Math.Max(50, Preview.ActualWidth - 200));
}
