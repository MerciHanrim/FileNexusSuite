using FileNexus.Core;

namespace FileNexus.Core.Tests;

public class ShortcutTests
{
    [Theory]
    [InlineData("Ctrl+1", "Ctrl+1")]
    [InlineData("ctrl+shift+a", "Ctrl+Shift+A")]
    [InlineData("Ctrl+Shift+!", "Ctrl+Shift+1")]
    [InlineData("Ctrl+Shift++", "Ctrl+Shift+=")]
    [InlineData("Shift+Alt+F12", "Shift+Alt+F12")]
    [InlineData("F5", "F5")]
    [InlineData("Ctrl+PgUp", "Ctrl+PgUp")]
    [InlineData("Ctrl+-", "Ctrl+-")]
    public void Reads_v1_notation(string saved, string shown)
    {
        var s = Shortcut.Parse(saved);
        Assert.Equal(shown, s?.ToString());
        Assert.True(s!.IsUsable);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("Shift+A")]
    [InlineData("Ctrl+C")]
    [InlineData("Ctrl+F")]
    [InlineData("Alt+F4")]
    public void Refuses_keys_that_type_or_are_taken(string keys) => Assert.False(Shortcut.Parse(keys)!.IsUsable);

    [Theory]
    [InlineData("")]
    [InlineData("Ctrl+")]
    [InlineData("F25")]
    [InlineData("Meta+1")]
    [InlineData("Ctrl+Del")]
    public void Unknown_text_is_no_shortcut(string text) => Assert.Null(Shortcut.Parse(text));

    [Fact]
    public void Cleans_saved_settings() =>
        Assert.Equal(["Ctrl+1", "F2", "Ctrl+3", "", ""], Shortcut.Clean(["a", "F2", "nonsense", "F2", ""]));

    [Fact]
    public void A_shortcut_in_use_is_exchanged()
    {
        string[] all = ["Ctrl+1", "Ctrl+2", "Ctrl+3"];
        Shortcut.Assign(all, 0, "Ctrl+3");
        Assert.Equal(["Ctrl+3", "Ctrl+2", "Ctrl+1"], all);
        Shortcut.Assign(all, 0, "Ctrl+3");
        Assert.Equal(["Ctrl+3", "Ctrl+2", "Ctrl+1"], all);
        Shortcut.Assign(all, 1, "F2");
        Assert.Equal(["Ctrl+3", "F2", "Ctrl+1"], all);
    }
}
