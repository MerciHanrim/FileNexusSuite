using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using FileNexus.Core;

namespace FileNexus.App;

/// <summary>One line of a file list.</summary>
public class FileRow(string path)
{
    public string Path { get; } = path;
    public string Name => System.IO.Path.GetFileName(Path);
    public string Stem => System.IO.Path.GetFileNameWithoutExtension(Path);
    public string Extension => System.IO.Path.GetExtension(Path);
    public string Folder => System.IO.Path.GetDirectoryName(Path) ?? "";
    /// <summary>The last two folders, which tell more than the beginning of a long path.</summary>
    public string ShortFolder => Folder.Split('\\', StringSplitOptions.RemoveEmptyEntries) is { Length: > 2 } parts ? string.Join(" › ", parts[^2..]) : Folder;
    /// <summary>Whether this file is being worked on right now.</summary>
    public virtual bool Working => false;
    /// <summary>What screen readers say.</summary>
    public virtual string Caption => Name;
}

/// <summary>List box that can select many rows in one step; adding them one by one is slow with thousands of files.</summary>
public sealed class FileList : ListBox
{
    public void SelectAllOf(IEnumerable<object> items) => SetSelectedItems(items);
}

/// <summary>File list with sorting by name and reordering by drag and drop. Shared by the tabs.</summary>
public partial class FileTable : UserControl
{
    /// <summary>The title the list was last sorted by, and the order; null once files were added or moved.</summary>
    private Button? _sortedBy;
    private bool _ascending;

    public FileTable()
    {
        InitializeComponent();
        SizeChanged += FitDetail;
    }

    public static readonly DependencyProperty PathWidthProperty = DependencyProperty.Register(nameof(PathWidth), typeof(double), typeof(FileTable), new PropertyMetadata(180.0));
    public static readonly DependencyProperty DetailProperty = DependencyProperty.Register(nameof(Detail), typeof(DataTemplate), typeof(FileTable), new PropertyMetadata(new DataTemplate()));
    public double PathWidth { get => (double)GetValue(PathWidthProperty); set => SetValue(PathWidthProperty, value); }
    /// <summary>Optional column between the file name and the folder. It shares the room evenly with the name.</summary>
    public DataTemplate Detail { get => (DataTemplate)GetValue(DetailProperty); set => SetValue(DetailProperty, value); }
    public static readonly DependencyProperty DetailWidthProperty = DependencyProperty.Register(nameof(DetailWidth), typeof(double), typeof(FileTable), new PropertyMetadata(0.0));
    public double DetailWidth { get => (double)GetValue(DetailWidthProperty); private set => SetValue(DetailWidthProperty, value); }

    private void FitDetail(object? sender, EventArgs e)
    {
        if (DetailHeader.Text.Length > 0) DetailWidth = Math.Max(80, (ActualWidth - PathWidth - StatusWidth - 20) / 2);
    }

    public static readonly DependencyProperty StatusWidthProperty = DependencyProperty.Register(nameof(StatusWidth), typeof(double), typeof(FileTable), new PropertyMetadata(0.0));
    public static readonly DependencyProperty StatusProperty = DependencyProperty.Register(nameof(Status), typeof(DataTemplate), typeof(FileTable), new PropertyMetadata(new DataTemplate()));
    public double StatusWidth { get => (double)GetValue(StatusWidthProperty); set => SetValue(StatusWidthProperty, value); }
    /// <summary>Optional last column with the state of each file.</summary>
    public DataTemplate Status { get => (DataTemplate)GetValue(StatusProperty); set => SetValue(StatusProperty, value); }

    /// <summary>False where the table lies within a card.</summary>
    public bool Framed
    {
        set
        {
            Frame.BorderThickness = new(value ? 1 : 0);
            if (!value) Header.Background = Brushes.Transparent;
        }
    }

    public event Action? RowsChanged;
    public event Action? SelectionChanged;
    public event RoutedEventHandler? DeletePressed;

    /// <summary>The text that takes the place of an empty list was clicked.</summary>
    public event RoutedEventHandler? EmptyClick;

    public List<FileRow> Rows { get; private set; } = [];
    public List<FileRow> SelectedRows => [.. SelectedIndexes().Select(i => Rows[i])];

    /// <summary>Set while a task works on the files: the order cannot be changed then.</summary>
    public bool Locked { get => !NameHeader.IsEnabled; set => NameHeader.IsEnabled = PathHeader.IsEnabled = !value; }

    public void SetHeaders(string name, string path, string status = "", string detail = "")
    {
        (NameHeader.Content, PathHeader.Content, StatusHeader.Text, DetailHeader.Text) = (name, path, status, detail);
        FitDetail(this, EventArgs.Empty);
    }

    /// <summary>Shows this text while the list is empty.</summary>
    public void SetEmptyNote(string text, string formats)
    {
        (EmptyNote.Content, EmptyNote.Tag) = (text, formats);
        ShowEmptyNote();
    }

    private void ShowEmptyNote()
    {
        bool empty = Rows.Count == 0 && EmptyNote.Content != null;
        EmptyNote.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        Header.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
    }

    private void EmptyNoteClick(object sender, RoutedEventArgs e) => EmptyClick?.Invoke(this, e);

    /// <summary>Scrolls to a row, unless the mouse is over the list: the user is looking at something else then.</summary>
    public void Follow(FileRow row)
    {
        if (!IsMouseOver) List.ScrollIntoView(row);
    }

    public void Append(IEnumerable<FileRow> rows)
    {
        _sortedBy = null;
        SetRows([.. Rows, .. rows], SelectedRows);
    }

    public void Clear() => SetRows([], []);

    /// <summary>Puts other rows in place of the present ones, such as the same files after renaming.</summary>
    public void Replace(IEnumerable<FileRow> rows) => SetRows([.. rows], []);

    /// <returns>How many rows were removed.</returns>
    public int RemoveSelected()
    {
        var sel = SelectedIndexes().ToHashSet();
        if (sel.Count > 0) SetRows([.. Rows.Where((_, i) => !sel.Contains(i))], []);
        return sel.Count;
    }

    /// <summary>Moves the selected rows one step up (-1) or down (+1).</summary>
    public void Step(int delta)
    {
        if (RowOrder.Step(Rows, SelectedIndexes(), delta) is { } moved) Reorder(moved);
    }

    private void Reorder(List<FileRow> moved)
    {
        _sortedBy = null;
        SetRows(moved, SelectedRows);
    }

    private void SetRows(List<FileRow> rows, List<FileRow> selected)
    {
        var keep = selected.ToHashSet();
        Rows = rows;
        List.ItemsSource = rows;
        List.SelectAllOf(rows.Where(keep.Contains));
        if (List.SelectedItem != null) List.ScrollIntoView(List.SelectedItem);
        foreach (var title in new[] { NameHeader, PathHeader }) title.Tag = rows.Count < 2 ? "" : title != _sortedBy ? "none" : _ascending ? "asc" : "desc";
        ShowEmptyNote();
        RowsChanged?.Invoke();
    }

    private List<int> SelectedIndexes()
    {
        var sel = List.SelectedItems.Cast<FileRow>().ToHashSet();
        return [.. Enumerable.Range(0, Rows.Count).Where(i => sel.Contains(Rows[i]))];
    }

    /// <summary>Keeps the headers above their columns when the scroll bar takes some of the width.</summary>
    private void ListScrolled(object sender, ScrollChangedEventArgs e) =>
        Header.Padding = new(0, 0, ((ScrollViewer)e.OriginalSource).ComputedVerticalScrollBarVisibility == Visibility.Visible ? 12 : 1, 0);

    private void ListSelectionChanged(object sender, SelectionChangedEventArgs e) => SelectionChanged?.Invoke();

    private void ListKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Delete or Key.Back)) return;
        DeletePressed?.Invoke(this, e);
        e.Handled = true;
    }

    private void SortByName(object sender, RoutedEventArgs e) => Sort(NameHeader, r => r.Name, r => r.Folder);
    private void SortByFolder(object sender, RoutedEventArgs e) => Sort(PathHeader, r => r.Folder, r => r.Name);

    /// <summary>The second click on the same title turns the order round. Rows that are equal then follow the other column, always ascending.</summary>
    private void Sort(Button title, Func<FileRow, string> first, Func<FileRow, string> second)
    {
        _ascending = title != _sortedBy || !_ascending;
        _sortedBy = title;
        var names = NaturalNameComparer.Instance;
        var sorted = _ascending ? Rows.OrderBy(first, names) : Rows.OrderByDescending(first, names);
        SetRows([.. sorted.ThenBy(second, names)], SelectedRows);
    }

    private void ResizePathColumn(object sender, DragDeltaEventArgs e) =>
        SetPathWidth(Math.Clamp(PathWidth - e.HorizontalChange, 60, Math.Max(60, List.ActualWidth - StatusWidth - 240)));

    private void SetPathWidth(double width)
    {
        PathWidth = width;
        FitDetail(this, EventArgs.Empty);
    }

    // ── Dragging rows to reorder ─────────────────────────────────

    private const string RowFormat = "FileNexus.Rows";
    private Point _pressedAt;
    private ListBoxItem? _pressed;
    private bool _selectOnRelease;

    private ListBoxItem? RowAt(object source) => source is DependencyObject d ? ItemsControl.ContainerFromElement(List, d) as ListBoxItem : null;

    private void RowMouseDown(object sender, MouseButtonEventArgs e)
    {
        _pressed = e.ClickCount == 1 ? RowAt(e.OriginalSource) : null;
        _pressedAt = e.GetPosition(List);
        // pressing inside a multi-selection must not dissolve it before the drag starts
        _selectOnRelease = _pressed is { IsSelected: true } && Keyboard.Modifiers == ModifierKeys.None && List.SelectedItems.Count > 1;
        if (!_selectOnRelease) return;
        _pressed!.Focus();
        e.Handled = true;
    }

    private void RowMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_selectOnRelease && _pressed != null) List.SelectedItem = _pressed.DataContext;
        _pressed = null;
        _selectOnRelease = false;
    }

    private void RowMouseMove(object sender, MouseEventArgs e)
    {
        if (_pressed == null || e.LeftButton != MouseButtonState.Pressed || Locked) return;
        var d = e.GetPosition(List) - _pressedAt;
        if (Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        _pressed = null;
        _selectOnRelease = false;
        if (List.SelectedItems.Count == 0) return;
        List.ReleaseMouseCapture();
        DragDrop.DoDragDrop(List, new DataObject(RowFormat, "rows"), DragDropEffects.Move);
        DropLine.Visibility = Visibility.Collapsed;
    }

    /// <summary>Index before which dropped rows go, and the height of that gap in the list.</summary>
    private (int Index, double Y) Gap(DragEventArgs e)
    {
        if (RowAt(e.OriginalSource) is { } row)
        {
            int i = List.ItemContainerGenerator.IndexFromContainer(row);
            bool below = e.GetPosition(row).Y > row.ActualHeight / 2;
            return (below ? i + 1 : i, row.TranslatePoint(new Point(0, below ? row.ActualHeight : 0), List).Y);
        }
        var last = List.ItemContainerGenerator.ContainerFromIndex(Rows.Count - 1) as ListBoxItem;
        return (Rows.Count, last?.TranslatePoint(new Point(0, last.ActualHeight), List).Y ?? 0);
    }

    private void RowsDragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(RowFormat)) return;
        e.Effects = DragDropEffects.Move;
        e.Handled = true;
        DropLine.Width = List.ActualWidth;
        Canvas.SetTop(DropLine, Math.Max(0, Gap(e).Y - 1));
        DropLine.Visibility = Visibility.Visible;
        double y = e.GetPosition(List).Y;
        if ((y < 20 || y > List.ActualHeight - 20) && FindScroller(List) is { } s) s.ScrollToVerticalOffset(s.VerticalOffset + (y < 20 ? -1 : 1));
    }

    private static ScrollViewer? FindScroller(DependencyObject o)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
        {
            var c = VisualTreeHelper.GetChild(o, i);
            if ((c as ScrollViewer ?? FindScroller(c)) is { } s) return s;
        }
        return null;
    }

    private void RowsDragLeave(object sender, DragEventArgs e) => DropLine.Visibility = Visibility.Collapsed;

    private void RowsDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(RowFormat)) return;
        e.Handled = true;
        var sel = SelectedIndexes();
        var moved = RowOrder.Move(Rows, sel, Gap(e).Index);
        if (!moved.SequenceEqual(Rows)) Reorder(moved);
    }
}
