using System.Windows;
using System.Windows.Controls;

namespace FileNexus.App;

/// <summary>Takes files dropped from Explorer anywhere on a tab and highlights its drop zone meanwhile.</summary>
public static class FileDrop
{
    public static readonly DependencyProperty IsOverProperty = DependencyProperty.RegisterAttached("IsOver", typeof(bool), typeof(FileDrop), new PropertyMetadata(false));
    public static bool GetIsOver(DependencyObject o) => (bool)o.GetValue(IsOverProperty);
    public static void SetIsOver(DependencyObject o, bool value) => o.SetValue(IsOverProperty, value);

    /// <param name="accepts">Whether something in this list can be added right now.</param>
    public static void Attach(Control panel, UIElement zone, Func<string[], bool> accepts, Action<string[]> dropped)
    {
        static string[]? Paths(DragEventArgs e) => e.Data.GetDataPresent(DataFormats.FileDrop) ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;
        panel.AllowDrop = true;
        panel.PreviewDragOver += (_, e) =>
        {
            if (Paths(e) is not { } paths) return;
            bool ok = accepts(paths);
            e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None;
            SetIsOver(zone, ok);
            e.Handled = true;
        };
        panel.PreviewDragLeave += (_, _) => SetIsOver(zone, false);
        panel.PreviewDrop += (_, e) =>
        {
            if (Paths(e) is not { } paths) return;
            SetIsOver(zone, false);
            e.Handled = true;
            // let Explorer finish its drag before any message window opens
            if (accepts(paths)) panel.Dispatcher.BeginInvoke(() => dropped(paths));
        };
    }
}
