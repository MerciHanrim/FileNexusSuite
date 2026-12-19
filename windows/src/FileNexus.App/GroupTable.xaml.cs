using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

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
/// <param name="NewName">Empty until it is known.</param>
/// <param name="IsDone">Already has its new name; <paramref name="NewName"/> says so.</param>
/// <param name="Problem">Why the new name is not possible.</param>
public sealed record ItemLine(string Path, string NewName, bool IsDone, string? Problem)
{
    public bool IsGroup => false;
    public string OldName { get; } = System.IO.Path.GetFileName(Path);
    public bool IsSame => OldName == NewName;
    public string Caption => NewName.Length == 0 || IsSame ? OldName : $"{OldName} → {NewName} {Problem}".TrimEnd();
}

/// <summary>Folders with the files or subfolders in them, each with its new name.</summary>
public partial class GroupTable : UserControl
{
    public GroupTable() => InitializeComponent();

    public void SetHeaders(string oldName, string newName) => (OldHeader.Text, NewHeader.Text) = (oldName, newName);

    /// <summary>The text that takes the place of an empty list was clicked.</summary>
    public event Action? EmptyClick;
    private void EmptyNoteClick(object sender, RoutedEventArgs e) => EmptyClick?.Invoke();

    /// <summary>A folder is to be taken out of the list: its button was clicked, or Delete was pressed on its heading.</summary>
    public event Action<string>? Removed;

    public static readonly DependencyProperty CanRemoveProperty = DependencyProperty.Register(nameof(CanRemove), typeof(bool), typeof(GroupTable), new(true));
    public bool CanRemove { get => (bool)GetValue(CanRemoveProperty); set => SetValue(CanRemoveProperty, value); }

    /// <summary>What the button of a heading does.</summary>
    public static readonly DependencyProperty RemoveNoteProperty = DependencyProperty.Register(nameof(RemoveNote), typeof(string), typeof(GroupTable), new(""));
    public string RemoveNote { get => (string)GetValue(RemoveNoteProperty); set => SetValue(RemoveNoteProperty, value); }

    private void RemoveClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: GroupLine line }) Remove(line);
    }

    private void LinesKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete || Lines.SelectedItem is not GroupLine line) return;
        e.Handled = true;
        Remove(line);
    }

    private void Remove(GroupLine line)
    {
        if (CanRemove) Removed?.Invoke(line.Folder);
    }

    public void SetEmptyNote(string text, string detail) => (EmptyNote.Content, EmptyNote.Tag) = (text, detail);

    /// <summary>Shows other lines without losing the place in the list.</summary>
    public void Show(IReadOnlyList<object> lines)
    {
        var scroller = Scroller(Lines);
        var offset = scroller?.VerticalOffset ?? 0;
        Lines.ItemsSource = lines;
        scroller?.ScrollToVerticalOffset(offset);
        EmptyNote.Visibility = lines.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Table.Visibility = lines.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private static ScrollViewer? Scroller(DependencyObject o)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
            if (VisualTreeHelper.GetChild(o, i) is var c && (c as ScrollViewer ?? Scroller(c)) is { } found) return found;
        return null;
    }

    public void ScrollTo(object line) => Lines.ScrollIntoView(line);
}
