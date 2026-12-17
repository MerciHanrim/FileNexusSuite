using System.Text.Json.Nodes;

namespace FileNexus.App;

/// <summary>What the main window needs from each tab.</summary>
public interface ITabPanel
{
    bool IsBusy { get; }
    void Stop();
    void Retranslate();
    void LoadSettings(JsonObject section);
    void SaveSettings(JsonObject section);
}
