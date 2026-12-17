using System.Windows.Controls;

namespace FileNexus.App;

/// <summary>One of a few choices, side by side. Unlike in a plain list box, Ctrl and a click cannot leave it without a choice.</summary>
public sealed class Choice : ListBox
{
    private bool _labelling;

    /// <summary>Names the choices, for example in another language. What is chosen stays chosen; at first it is the first one.</summary>
    public void SetItems(params string[] names)
    {
        _labelling = true;
        int selected = Math.Max(0, SelectedIndex);
        ItemsSource = names;
        SelectedIndex = selected;
        _labelling = false;
    }

    protected override void OnSelectionChanged(SelectionChangedEventArgs e)
    {
        if (_labelling) return;
        if (SelectedIndex < 0 && e.RemovedItems.Count > 0 && Items.Contains(e.RemovedItems[0])) SelectedItem = e.RemovedItems[0];
        else base.OnSelectionChanged(e);
    }
}
