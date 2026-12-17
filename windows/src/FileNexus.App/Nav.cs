using System.Windows;

namespace FileNexus.App;

/// <summary>Values the templates of the main window need: the menu at the left and the buttons of the title bar.</summary>
public static class Nav
{
    /// <summary>Title above the first entry of a group.</summary>
    public static readonly DependencyProperty GroupProperty = DependencyProperty.RegisterAttached("Group", typeof(string), typeof(Nav), new PropertyMetadata(null));
    public static string? GetGroup(DependencyObject o) => (string?)o.GetValue(GroupProperty);
    public static void SetGroup(DependencyObject o, string? value) => o.SetValue(GroupProperty, value);

    /// <summary>What the screen of an entry is for.</summary>
    public static readonly DependencyProperty AboutProperty = DependencyProperty.RegisterAttached("About", typeof(string), typeof(Nav), new PropertyMetadata(null));
    public static string? GetAbout(DependencyObject o) => (string?)o.GetValue(AboutProperty);
    public static void SetAbout(DependencyObject o, string? value) => o.SetValue(AboutProperty, value);

    /// <summary>The menu shows only its icons.</summary>
    public static readonly DependencyProperty NarrowProperty = DependencyProperty.RegisterAttached("Narrow", typeof(bool), typeof(Nav),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));
    public static bool GetNarrow(DependencyObject o) => (bool)o.GetValue(NarrowProperty);
    public static void SetNarrow(DependencyObject o, bool value) => o.SetValue(NarrowProperty, value);

    /// <summary>The mouse is over a button that Windows treats as part of the title bar, so WPF does not notice it.</summary>
    public static readonly DependencyProperty HotProperty = DependencyProperty.RegisterAttached("Hot", typeof(bool), typeof(Nav), new PropertyMetadata(false));
    public static bool GetHot(DependencyObject o) => (bool)o.GetValue(HotProperty);
    public static void SetHot(DependencyObject o, bool value) => o.SetValue(HotProperty, value);
}
