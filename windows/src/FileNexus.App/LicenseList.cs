using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace FileNexus.App;

/// <summary>The license page: the program itself and everything shipped with it.</summary>
public static class LicenseList
{
    private sealed record Part(string Name, string License, string Copyright, string Url, string Note, Func<string>? Text);

    private static readonly Part[] Parts =
    [
        new("File Nexus Suite", "MIT License", App.Copyright, "https://github.com/MerciHanrim/FileNexusSuite", "", () => Mit(App.Copyright)),
        new(".NET · WPF", "MIT License", "Copyright © .NET Foundation and Contributors", "https://github.com/dotnet", "Runtime and user interface",
            () => Mit("Copyright © .NET Foundation and Contributors")),
        new("AvalonEdit", "MIT License", "Copyright © 2000-2025 AlphaSierraPapa for the SharpDevelop Team", "https://github.com/icsharpcode/AvalonEdit", "Text Fixer",
            () => Mit("Copyright © 2000-2025 AlphaSierraPapa for the SharpDevelop Team")),
        new("PdfPig", "Apache License 2.0", "Copyright © UglyToad and contributors", "https://github.com/UglyToad/PdfPig", "PDF → TXT", () => Resource("Apache-2.0.txt")),
        // unmodified; the license asks to say where its source code is
        new("UTF.Unknown", "Mozilla Public License 1.1", "Copyright © Julian Verdurmen, Rustam Sayfutdinov, Rudi Pettazzi, Shy Shalom and contributors", "https://github.com/CharsetDetector/UTF-unknown",
            "Encoding detection. Used unmodified; the source code is available at the address above.\nLicense text: https://www.mozilla.org/MPL/1.1/", null),
        new("Inno Setup", "Inno Setup License", "Copyright © 1997-2026 Jordan Russell. Portions Copyright © 2000-2026 Martijn Laan", "https://jrsoftware.org", "Installer and uninstaller of the installed version",
            () => Resource("InnoSetup-LICENSE.txt")),
    ];

    private static TextBlock Line(string text, double size, string color, double top = 4)
    {
        var t = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, top, 0, 0) };
        t.SetResourceReference(TextBlock.ForegroundProperty, color);
        return t;
    }

    public static void Fill(Panel panel)
    {
        foreach (var part in Parts)
        {
            var name = Line(part.Name, 14, "Text", 0);
            name.FontWeight = FontWeights.Bold;
            var license = Line(part.License, 12, "Accent", 0);
            license.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(license, Dock.Right);
            var link = new Hyperlink(new Run(part.Url)) { NavigateUri = new Uri(part.Url) };
            link.SetResourceReference(TextElement.ForegroundProperty, "Accent");
            link.RequestNavigate += (_, e) => Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
            var body = new StackPanel
            {
                Children = { new DockPanel { Children = { license, name } }, Line(part.Copyright, 12, "Muted"), new TextBlock(link) { FontSize = 12, Margin = new Thickness(0, 4, 0, 0) } },
            };
            if (part.Note.Length > 0) body.Children.Add(Line(part.Note, 12, "Text", 8));
            if (part.Text is { } text) AddText(body, text);
            panel.Children.Add(new Border { Style = (Style)Application.Current.FindResource("Card"), Padding = new Thickness(16, 13, 16, 13), Margin = new Thickness(0, 6, 0, 6), Child = body });
        }
    }

    /// <summary>A button that opens the whole text of a license.</summary>
    private static void AddText(Panel body, Func<string> text)
    {
        var box = new TextBox
        {
            IsReadOnly = true, Visibility = Visibility.Collapsed, MaxHeight = 220, Padding = new Thickness(8), Margin = new Thickness(0, 8, 0, 0), FontSize = 12, BorderThickness = new Thickness(1),
            TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new FontFamily("Consolas"),
        };
        box.SetResourceReference(Control.BackgroundProperty, "Srf2");
        box.SetResourceReference(Control.ForegroundProperty, "Text");
        box.SetResourceReference(Control.BorderBrushProperty, "Border");
        var toggle = new Button { Style = (Style)Application.Current.FindResource("Flat"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0), Tag = box };
        toggle.Click += (_, _) =>
        {
            if (box.Text.Length == 0) box.Text = text();
            box.Visibility = box.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            Label(toggle);
        };
        body.Children.Add(toggle);
        body.Children.Add(box);
    }

    private static void Label(Button toggle) =>
        toggle.Content = Loc.Tr("SettingsDialog", Loc.LicenseText) + (((TextBox)toggle.Tag).Visibility == Visibility.Visible ? "  ▲" : "  ▼");

    public static void Retranslate(Panel panel)
    {
        foreach (Border card in panel.Children)
            foreach (var toggle in ((Panel)card.Child).Children.OfType<Button>()) Label(toggle);
    }

    private static string Resource(string name)
    {
        using var s = new StreamReader(typeof(LicenseList).Assembly.GetManifestResourceStream(name)!);
        return s.ReadToEnd();
    }

    private static string Mit(string copyright) => $"""
        MIT License

        {copyright}

        Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

        The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

        THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
        """;
}
