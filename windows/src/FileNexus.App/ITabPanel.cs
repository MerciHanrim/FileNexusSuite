using System.Text.Json.Nodes;

namespace FileNexus.App;

/// <summary>What the main window needs from each tab.</summary>
public interface ITabPanel
{
    bool IsBusy { get; }
    void Stop();
    /// <summary>Puts files on the screen, as if they had been dropped there.</summary>
    void Take(string[] paths);
    /// <summary>Whether this function has a use for the files.</summary>
    bool Wants(string[] paths);
    RunBar Bar { get; }
    void Retranslate();
    void LoadSettings(JsonObject section);
    void SaveSettings(JsonObject section);
}
