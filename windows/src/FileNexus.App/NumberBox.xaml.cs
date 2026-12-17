using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace FileNexus.App;

/// <summary>Whole number within limits: typed, or changed with the arrows, arrow keys or mouse wheel.</summary>
public partial class NumberBox : UserControl
{
    private int _value;

    public NumberBox() => InitializeComponent();

    public event Action? Changed;

    public int Minimum { get; set; }
    public int Maximum { get; set; } = 9999;
    public string Caption { set => AutomationProperties.SetName(Field, value); }

    public int Value
    {
        get => int.TryParse(Field.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var typed) ? Math.Clamp(typed, Minimum, Maximum) : _value;
        set
        {
            _value = Math.Clamp(value, Minimum, Maximum);
            Field.Text = _value.ToString(CultureInfo.InvariantCulture);
        }
    }

    private void Typed(object sender, TextChangedEventArgs e) => Changed?.Invoke();
    private void UpClick(object sender, RoutedEventArgs e) => Value++;
    private void DownClick(object sender, RoutedEventArgs e) => Value--;
    private void FieldLeft(object sender, KeyboardFocusChangedEventArgs e) => Value = Value;   // shows the number really used
    private void DigitsOnly(object sender, TextCompositionEventArgs e) => e.Handled = !e.Text.All(char.IsAsciiDigit);

    private void Pasting(object sender, DataObjectPastingEventArgs e)
    {
        if (e.DataObject.GetData(DataFormats.UnicodeText) is not string s || !s.All(char.IsAsciiDigit)) e.CancelCommand();
    }

    private void FieldKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Up or Key.Down)) return;
        Value += e.Key == Key.Up ? 1 : -1;
        e.Handled = true;
    }

    private void Wheel(object sender, MouseWheelEventArgs e)
    {
        if (!Field.IsKeyboardFocused) return;   // otherwise scrolling the page would change it
        Value += Math.Sign(e.Delta);
        e.Handled = true;
    }
}
