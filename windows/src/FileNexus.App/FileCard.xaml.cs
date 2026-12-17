using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace FileNexus.App;

/// <summary>The file list of a screen with its buttons. Files can be dropped anywhere on the screen.</summary>
public partial class FileCard : UserControl
{
    private bool _locked;

    public FileCard() => InitializeComponent();

    /// <summary>The button for files, or the empty list, was clicked.</summary>
    public event Action? FilesWanted;
    /// <summary>Without a handler there is no button for folders.</summary>
    public event Action? FolderWanted;
    public event Action? RowsChanged, SelectionChanged;

    /// <summary>Asked before all files are taken off the list.</summary>
    public Func<bool>? ConfirmClear { get; set; }

    /// <summary>Set while a task works on the files.</summary>
    public bool Locked
    {
        get => _locked;
        set
        {
            _locked = value;
            AddFiles.IsEnabled = AddFolder.IsEnabled = SelectionTools.IsEnabled = !value;
            Table.Locked = value;
            ShowCount();
        }
    }

    public void Retranslate()
    {
        static string T(string source) => Loc.Tr("TextMergerPanel", source);
        AddFiles.Content = T("Add Files");
        AddFolder.Content = T("Add Folder");
        AddFolder.Visibility = FolderWanted == null ? Visibility.Collapsed : Visibility.Visible;
        DeleteButton.Content = T("Delete Selected");
        foreach (var (button, name) in new[] { (DeleteAll, "Delete All"), (Up, "Up"), (Down, "Down") })
        {
            button.ToolTip = T(name);
            AutomationProperties.SetName(button, T(name));
        }
        foreach (var row in Table.Rows) (row as WorkRow)?.Refresh();
        ShowCount();
    }

    private void ShowCount()
    {
        Count.Text = Loc.Tr("TextConverterPanel", "%1 files", $"{Table.Rows.Count:N0}");
        DeleteAll.IsEnabled = !_locked && Table.Rows.Count > 0;
        Count.Opacity = Table.Rows.Count > 0 ? 1 : 0;
        DeleteAll.Visibility = Table.Rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void TableChanged()
    {
        ShowCount();
        RowsChanged?.Invoke();
    }

    private void SelectionMoved()
    {
        SelectionTools.Visibility = Table.SelectedRows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        FitToolbar();
        SelectionChanged?.Invoke();
    }

    /// <summary>In a small window, the number of files gives way to the buttons for the selected ones.</summary>
    private void FitToolbar() => Count.Visibility = SelectionTools.IsVisible && ActualWidth < 570 ? Visibility.Collapsed : Visibility.Visible;
    private void ToolbarSized(object sender, SizeChangedEventArgs e) => FitToolbar();

    private void AddFilesClick(object sender, RoutedEventArgs e) => FilesWanted?.Invoke();
    private void AddFolderClick(object sender, RoutedEventArgs e) => FolderWanted?.Invoke();
    private void UpClick(object sender, RoutedEventArgs e) => Table.Step(-1);
    private void DownClick(object sender, RoutedEventArgs e) => Table.Step(1);

    private void DeleteSelected(object? sender, RoutedEventArgs? e)
    {
        if (!_locked) Table.RemoveSelected();
    }

    private void DeleteAllClick(object sender, RoutedEventArgs e)
    {
        if (ConfirmClear?.Invoke() != false) Table.Clear();
    }
}
