using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace FileNexus.App;

/// <summary>Field for a folder or a file, with buttons for choosing one and for leaving it empty.</summary>
public partial class FolderBox : UserControl
{
    private string _hint = "";

    public FolderBox()
    {
        InitializeComponent();
        Loaded += (_, _) => { if (Window.GetWindow(this) is { } w) { w.Activated -= Returned; w.Activated += Returned; } ShowMissing(); };
        Unloaded += (_, _) => { if (Window.GetWindow(this) is { } w) w.Activated -= Returned; };
    }

    /// <summary>The folder may have been deleted or its drive connected in the meantime.</summary>
    private void Returned(object? sender, EventArgs e) => ShowMissing();

    public event Action? Changed;

    /// <summary>File types as in a file dialog. With it, the field takes a file instead of a folder.</summary>
    public string? FileTypes { get; set; }

    public string Text { get => Field.Text.Trim(); set => Field.Text = value; }

    /// <param name="name">What the folder is for.</param>
    /// <param name="hint">What happens while the field is empty.</param>
    public void SetLabels(string name, string hint)
    {
        _hint = hint;
        Field.Tag = hint;
        AutomationProperties.SetName(Field, name);
        Browse.Content = Loc.Tr("", Loc.Change);
        Browse.ToolTip = FileTypes != null ? name : Loc.Tr("TextConverterPanel", "Select Folder");
        AutomationProperties.SetName(Clear, Loc.Tr("TextMergerPanel", "Reset"));
        Clear.ToolTip = $"{Loc.Tr("TextMergerPanel", "Reset")} — {hint}";
        Missing.Text = Loc.Tr("", Loc.FolderGone);
        ShowTip();
    }

    /// <summary>Whether results can go here. If the folder is gone, the user can choose another one or create it again on the spot.</summary>
    public bool Ready()
    {
        var folder = Text;
        if (folder.Length == 0 || AppConfig.HasFolder(folder)) return true;
        ShowMissing();
        var owner = Window.GetWindow(this);
        var title = Loc.Tr("TextConverterPanel", "Warning");
        switch (MessageDialog.Show(owner, "warn", title, Loc.Tr("", Loc.FolderAsk, folder), Loc.Tr("", Loc.ChooseFolder), Loc.Tr("", Loc.CreateFolder)))
        {
            case true: return Choose();
            case false:
                if (Path.IsPathFullyQualified(folder) && AppConfig.TryCreate(folder)) { ShowMissing(); return true; }
                MessageDialog.Show(owner, "error", title, Loc.Tr("", Loc.NotCreated, folder));
                return false;
            default: return false;
        }
    }

    /// <summary>Says below the field that the folder is gone. Asks in the background, as a network drive can take its time.</summary>
    private async void ShowMissing()
    {
        var folder = Text;
        bool gone = FileTypes == null && folder.Length > 0 && folder != AppConfig.DefaultOutputDir && !Field.IsKeyboardFocused && !await Task.Run(() => Directory.Exists(folder));
        if (folder != Text) return;   // changed meanwhile, which has asked again
        Missing.Text = Loc.Tr("", Loc.FolderGone);
        Missing.Visibility = gone ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowTip() => Field.ToolTip = Text.Length > 0 ? Text : _hint;

    private void FieldChanged(object sender, TextChangedEventArgs e)
    {
        Clear.Visibility = Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowTip();
        ShowEnd();
        ShowMissing();
        Changed?.Invoke();
    }

    /// <summary>A path that does not fit is shown without its first folders, as the last ones tell more. While it is being edited, all of it is there.</summary>
    private void ShowEnd()
    {
        var text = Text;
        double room = Field.ActualWidth - Field.Padding.Right - 29;
        bool cut = !Field.IsKeyboardFocused && room > 0 && WidthOf(text) > room;
        if (cut)
        {
            var parts = text.Split('\\', '/');
            int from = Math.Min(2, parts.Length - 1);
            string Cut() => from < 1 ? text : $"{parts[0]}\\…\\{string.Join('\\', parts[from..])}";
            while (from < parts.Length - 1 && WidthOf(Cut()) > room) from++;
            Short.Text = Cut();
            Short.MaxWidth = room;
        }
        Short.Visibility = cut ? Visibility.Visible : Visibility.Collapsed;
        if (cut) Field.Foreground = Brushes.Transparent; else Field.ClearValue(ForegroundProperty);
    }

    private double WidthOf(string text) => new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
        new Typeface(Field.FontFamily, Field.FontStyle, Field.FontWeight, Field.FontStretch), Field.FontSize, Brushes.Black, 1).WidthIncludingTrailingWhitespace;

    private void FieldSized(object sender, SizeChangedEventArgs e) => ShowEnd();
    private void FieldFocused(object sender, DependencyPropertyChangedEventArgs e) { ShowEnd(); ShowMissing(); }

    /// <summary>Keeps the path clear of the buttons inside the field.</summary>
    private void ButtonsSized(object sender, SizeChangedEventArgs e)
    {
        Field.Padding = new Thickness(0, 0, e.NewSize.Width, 0);
        ShowEnd();
    }

    private void ClearClick(object sender, RoutedEventArgs e)
    {
        Field.Clear();
        Field.Focus();
    }

    private void BrowseClick(object sender, RoutedEventArgs e)
    {
        if (FileTypes != null)
        {
            var files = new OpenFileDialog { Title = AutomationProperties.GetName(Field), Filter = FileTypes };
            if (files.ShowDialog(Window.GetWindow(this)) == true) Field.Text = files.FileName;
            return;
        }
        Choose();
    }

    private bool Choose()
    {
        var dialog = new OpenFolderDialog { Title = Loc.Tr("TextConverterPanel", "Select Folder"), InitialDirectory = AppConfig.Nearest(Text.Length > 0 ? Text : AppConfig.OutputDir) };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return false;
        Field.Text = dialog.FolderName;
        return true;
    }
}
