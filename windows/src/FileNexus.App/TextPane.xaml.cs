using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using FileNexus.Core;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Rendering;

namespace FileNexus.App;

/// <summary>A large text with marked lines. Only the visible part is laid out, so whole books open at once.</summary>
public partial class TextPane : UserControl, IBackgroundRenderer
{
    private static readonly Brush Joined = Paint(0x48, 0xF1, 0xC4, 0x0F);
    private static readonly Brush Removed = Paint(0x4C, 0xE6, 0x7E, 0x22);
    private static readonly Brush Added = Paint(0x50, 0x4C, 0xAF, 0x50);
    private static readonly Brush Found = Paint(0x66, 0x3F, 0xA7, 0xFF);

    private IReadOnlyList<FixChange> _changes = [];
    private FixChange? _current;
    private List<int> _matches = [];
    private int _matchLength;

    public TextPane()
    {
        InitializeComponent();
        var options = Editor.Options;
        options.EnableHyperlinks = options.EnableEmailHyperlinks = options.CutCopyWholeLine = options.EnableRectangularSelection = options.EnableTextDragDrop = false;
        var area = Editor.TextArea;
        area.SelectionCornerRadius = 0;
        area.SelectionBorder = null;
        area.SelectionForeground = null;
        area.SetResourceReference(TextArea.SelectionBrushProperty, "AccentDisabled");
        area.TextView.BackgroundRenderers.Add(this);
        Editor.AddHandler(CommandManager.PreviewExecutedEvent, new ExecutedRoutedEventHandler(BeforeCommand));
        Editor.TextChanged += (_, _) =>
        {
            _breaks = null;
            HintText.Visibility = TextLength == 0 ? Visibility.Visible : Visibility.Collapsed;
            Edited?.Invoke();
        };
    }

    /// <summary>
    /// Replaces the editor's own copying, which goes through the WPF clipboard (see <see cref="ClipboardText"/>),
    /// and its Enter and paste, which would repeat a break that exists only for display.
    /// </summary>
    private void BeforeCommand(object sender, ExecutedRoutedEventArgs e)
    {
        bool cut = e.Command == ApplicationCommands.Cut, enter = e.Command == EditingCommands.EnterParagraphBreak || e.Command == EditingCommands.EnterLineBreak;
        if (!cut && !enter && e.Command != ApplicationCommands.Copy && e.Command != ApplicationCommands.Paste) return;
        e.Handled = true;
        try
        {
            if (enter) Insert("\n");
            else if (e.Command == ApplicationCommands.Paste) Insert(SoftBreaks.Add(Clipboard.GetText()));
            else if (Editor.SelectionLength > 0)
            {
                ClipboardText.Set(SoftBreaks.Remove(Editor.SelectedText));
                if (cut) Insert("");
            }
        }
        catch (Exception x) when (x is Win32Exception or ExternalException) { Log.Write("❌ " + x.Message); }
    }

    private void Insert(string text)
    {
        if (IsReadOnly || (text.Length == 0 && Editor.SelectionLength == 0)) return;
        int start = Editor.SelectionStart, length = Editor.SelectionLength;
        Editor.Select(start, 0);
        Editor.Document.Replace(start, length, text);
        Editor.CaretOffset = start + text.Length;
        Editor.TextArea.Caret.BringCaretToView();
    }

    public event Action? Edited;

    /// <summary>For a pane inside a card, which has a frame of its own.</summary>
    public bool Framed { set { if (!value) (Frame.BorderThickness, Frame.Padding) = (new(0), new(2, 0, 2, 8)); } }

    public bool Numbered
    {
        set
        {
            if (!value) return;
            var numbers = new Numbers(this) { Margin = new Thickness(8, 0, 14, 0) };
            numbers.SetResourceReference(Control.ForegroundProperty, "Faint");
            Editor.TextArea.LeftMargins.Add(numbers);
            numbers.SizeChanged += (_, _) => HintText.Margin = new Thickness(10 + numbers.ActualWidth + 22, 7, 14, 0);
        }
    }

    /// <summary>Numbers of the real lines: the rest of a line that is broken for display only gets none.</summary>
    private sealed class Numbers(TextPane pane) : LineNumberMargin
    {
        protected override void OnRender(DrawingContext drawing)
        {
            if (TextView is not { VisualLinesValid: true } view || pane.TextLength == 0) return;
            foreach (var line in view.VisualLines)
            {
                int shown = line.FirstDocumentLine.LineNumber - 1, number = pane.Breaks.RealLine(shown);
                if (pane.Breaks.ShownLine(number) != shown) continue;
                var text = new FormattedText((number + 1).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, emSize * 0.9,
                    (Brush)GetValue(Control.ForegroundProperty), VisualTreeHelper.GetDpi(this).PixelsPerDip);
                double middle = line.VisualTop + line.TextLines[0].Height / 2 - view.VerticalOffset;
                drawing.DrawText(text, new Point(RenderSize.Width - text.Width, middle - text.Height / 2));
            }
        }
    }

    /// <summary>Whether this pane shows the result of a correction rather than the original.</summary>
    public bool IsResult { get; set; }
    public bool IsReadOnly { get => Editor.IsReadOnly; set => Editor.IsReadOnly = value; }
    /// <summary>Length as displayed, which can be more than that of <see cref="Text"/>.</summary>
    public int TextLength => Editor.Document.TextLength;
    /// <summary>A break at the very end starts no line of its own.</summary>
    public int LineCount => TextLength == 0 ? 0 : Breaks.RealLine(Editor.Document.LineCount - 1) + (Editor.Document.GetCharAt(TextLength - 1) == '\n' ? 0 : 1);
    public string Hint { set => HintText.Text = value; }
    public string Caption { set => AutomationProperties.SetName(Editor, value); }

    public string Text
    {
        get => SoftBreaks.Remove(Editor.Document.Text);
        set
        {
            Editor.Text = SoftBreaks.Add(value);   // also starts a new undo history
            Editor.CaretOffset = 0;
            Editor.ScrollToHome();
        }
    }

    private SoftBreaks? _breaks;
    private SoftBreaks Breaks => _breaks ??= new(Editor.Document.Text);

    public bool IsBlank
    {
        get
        {
            for (int i = 0; i < TextLength; i++)
                if (!char.IsWhiteSpace(Editor.Document.GetCharAt(i))) return false;
            return true;
        }
    }

    // ── Marks ────────────────────────────────────────────────────

    public static Brush BrushOf(FixChangeKind kind) => kind switch
    {
        FixChangeKind.Joined => Joined, FixChangeKind.BlanksRemoved => Removed, _ => Added,
    };

    private static Brush Paint(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    /// <param name="changes">In the order of the lines.</param>
    public void Mark(IReadOnlyList<FixChange> changes, FixChange? current)
    {
        (_changes, _current) = (changes, current);
        Editor.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
    }

    public void MarkMatches(List<int> offsets, int length)
    {
        (_matches, _matchLength) = (offsets.ConvertAll(Breaks.ShownOffset), length);
        Editor.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
    }

    public KnownLayer Layer => KnownLayer.Background;

    private (int From, int Count) Lines(FixChange c) => IsResult ? (c.ResultLine, c.ResultCount) : (c.Line, c.Count);

    public void Draw(TextView view, DrawingContext drawing)
    {
        if (!view.VisualLinesValid || view.VisualLines.Count == 0) return;
        double width = view.ActualWidth;
        var accent = (Brush)FindResource("Accent");
        if (_changes.Count > 0) foreach (var line in view.VisualLines)
        {
            int shown = line.FirstDocumentLine.LineNumber - 1, number = Breaks.RealLine(shown);
            bool begins = Breaks.ShownLine(number) == shown;
            double top = line.VisualTop - view.ScrollOffset.Y;
            int i = First(_changes.Count, k => Lines(_changes[k]) is var (from, count) && from + count >= number);
            for (; i < _changes.Count && Lines(_changes[i]) is var (from, count) && from <= number; i++)
            {
                bool between = count == 0 && from == number && begins;
                if (!between && number >= from + count) continue;
                var brush = BrushOf(_changes[i].Kind);
                if (between) drawing.DrawRectangle(brush, null, new Rect(0, top - 1, width, 2));
                else for (int row = 0; row < line.TextLines.Count; row++)
                {
                    // as wide as the text; a blank line gets a short mark
                    var text = line.TextLines[row];
                    double y = line.GetTextLineVisualYPosition(text, VisualYPosition.LineTop) - view.ScrollOffset.Y;
                    drawing.DrawRectangle(brush, null, new Rect(0, y, Math.Max(text.Width + 4, 40), text.Height));
                }
                if (ReferenceEquals(_changes[i], _current)) drawing.DrawRectangle(accent, null, between ? new Rect(0, top - 1, width, 2) : new Rect(0, top, 3, line.Height));
            }
        }

        int start = view.VisualLines[0].StartOffset, end = view.VisualLines[^1].LastDocumentLine.EndOffset;
        for (int i = First(_matches.Count, k => _matches[k] + _matchLength > start); i < _matches.Count && _matches[i] < end; i++)
            foreach (var rect in BackgroundGeometryBuilder.GetRectsForSegment(view, new TextSegment { StartOffset = _matches[i], Length = _matchLength }))
                drawing.DrawRectangle(Found, null, rect);
    }

    /// <summary>First index for which the condition holds; it must hold for all later ones as well.</summary>
    private static int First(int count, Func<int, bool> holds)
    {
        int low = 0;
        while (low < count)
        {
            int mid = (low + count) / 2;
            if (holds(mid)) count = mid; else low = mid + 1;
        }
        return low;
    }

    // ── Moving ───────────────────────────────────────────────────

    /// <summary>Line (from 0) that contains a position in the text.</summary>
    public int LineAt(int offset) => Breaks.RealLine(ShownLineAt(Breaks.ShownOffset(offset)));
    private int ShownLineAt(int shownOffset) => Editor.Document.GetLineByOffset(shownOffset).LineNumber - 1;

    public void ShowLine(int line) => ScrollTo(Breaks.ShownLine(line));

    private void ScrollTo(int line)
    {
        line = Math.Clamp(line + 1, 1, Editor.Document.LineCount);
        // the height of wrapped lines is only known once they have been laid out, so the first jump is an estimate
        for (int i = 0; i < 2; i++)
        {
            Editor.ScrollTo(line, 1, VisualYPosition.LineTop, Editor.ViewportHeight / 3, 0);
            Editor.UpdateLayout();
        }
    }

    public void Select(int offset, int length)
    {
        offset = Breaks.ShownOffset(offset);
        Editor.Select(offset, Math.Min(length, TextLength - offset));
        ScrollTo(ShownLineAt(offset));
        Editor.TextArea.Caret.BringCaretToView();   // a match far down in a long paragraph
    }

    public void ClearSelection() => Editor.SelectionLength = 0;
}
