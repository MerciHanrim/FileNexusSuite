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
    /// <summary>Order the list was last sorted in; null once files were added or moved.</summary>
    private bool? _ascending;

    public FileTable() => InitializeComponent();

    public static readonly DependencyProperty PathWidthProperty = DependencyProperty.Register(nameof(PathWidth), typeof(double), typeof(FileTable), new PropertyMetadata(180.0));
    public static readonly DependencyProperty DetailProperty = DependencyProperty.Register(nameof(Detail), typeof(DataTemplate), typeof(FileTable), new PropertyMetadata(new DataTemplate()));
    public double PathWidth { get => (double)GetValue(PathWidthProperty); set => SetValue(PathWidthProperty, value); }
    /// <summary>Optional extra content between the file name and the folder.</summary>
    public DataTemplate Detail { get => (DataTemplate)GetValue(DetailProperty); set => SetValue(DetailProperty, value); }

    public event Action? RowsChanged;
    public event Action? SelectionChanged;
    public event RoutedEventHandler? DeletePressed;

    public List<FileRow> Rows { get; private set; } = [];
    public List<FileRow> SelectedRows => [.. SelectedIndexes().Select(i => Rows[i])];

    /// <summary>Set while a task works on the files: the order cannot be changed then.</summary>
    public bool Locked { get => !NameHeader.IsEnabled; set => NameHeader.IsEnabled = !value; }

    public void SetHeaders(string name, string path) => (NameHeader.Content, PathHeader.Text) = (name, path);

    public void Append(IEnumerable<FileRow> rows)
    {
        _ascending = null;
        SetRows([.. Rows, .. rows], SelectedRows);
    }

    public void Clear() => SetRows([], []);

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
        _ascending = null;
        SetRows(moved, SelectedRows);
    }

    private void SetRows(List<FileRow> rows, List<FileRow> selected)
    {
        var keep = selected.ToHashSet();
        Rows = rows;
        List.ItemsSource = rows;
        List.SelectAllOf(rows.Where(keep.Contains));
        if (List.SelectedItem != null) List.ScrollIntoView(List.SelectedItem);
        NameHeader.Tag = rows.Count < 2 ? "" : _ascending switch { true => "asc", false => "desc", null => "none" };
        RowsChanged?.Invoke();
    }

    private List<int> SelectedIndexes()
    {
        var sel = List.SelectedItems.Cast<FileRow>().ToHashSet();
        return [.. Enumerable.Range(0, Rows.Count).Where(i => sel.Contains(Rows[i]))];
    }

    private void ListSelectionChanged(object sender, SelectionChangedEventArgs e) => SelectionChanged?.Invoke();

    private void ListKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Delete or Key.Back)) return;
        DeletePressed?.Invoke(this, e);
        e.Handled = true;
    }

    private void SortClick(object sender, RoutedEventArgs e)
    {
        _ascending = _ascending != true;
        var sorted = _ascending == true
            ? Rows.OrderBy(r => r.Path, NaturalNameComparer.Instance)
            : Rows.OrderByDescending(r => r.Path, NaturalNameComparer.Instance);
        SetRows([.. sorted], SelectedRows);
    }

    private void ResizePathColumn(object sender, DragDeltaEventArgs e) =>
        PathWidth = Math.Clamp(PathWidth - e.HorizontalChange, 60, Math.Max(60, List.ActualWidth - 240));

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
