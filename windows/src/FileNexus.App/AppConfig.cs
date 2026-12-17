using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FileNexus.Core;

namespace FileNexus.App;

/// <summary>
/// FileNexusSuite.json next to the program, in the v1.x layout.
/// Keys this version does not know yet are kept as they are.
/// </summary>
public static class AppConfig
{
    public static readonly string AppDir = Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
    private static readonly string FilePath = Path.Combine(AppDir, "FileNexusSuite.json");
    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static JsonObject _root = [];

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath)) _root = JsonNode.Parse(File.ReadAllText(FilePath)) as JsonObject ?? [];
        }
        catch (JsonException)
        {
            // keep the unreadable file for the user instead of overwriting it on exit
            try { File.Copy(FilePath, FilePath + ".bad", true); } catch (Exception e) when (IsIo(e)) { }
        }
        catch (Exception e) when (IsIo(e)) { }
    }

    public static void Save()
    {
        try
        {
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, _root.ToJsonString(Format));
            File.Move(temp, FilePath, true);
        }
        catch (Exception e) when (IsIo(e)) { Log.Write($"⚠ Settings could not be saved: {e.Message}"); }
    }

    public static JsonObject Section(string name)
    {
        if (_root[name] is JsonObject o) return o;
        var created = new JsonObject();
        _root[name] = created;
        return created;
    }

    public static string Get(string key, string fallback) => Get(_root, key, fallback);
    public static void Set(string key, JsonNode value) => _root[key] = value;

    /// <summary>Reads a value, ignoring entries of the wrong type.</summary>
    public static T Get<T>(JsonObject from, string key, T fallback) =>
        from[key] is JsonValue v && v.TryGetValue<T>(out var value) ? value : fallback;

    /// <summary>Old and new output folder. Tabs that use the old one follow.</summary>
    public static event Action<string, string>? OutputDirChanged;

    /// <summary>Where results go unless a tab has a folder of its own. Setting it to "" restores the default.</summary>
    public static string OutputDir
    {
        get { var d = Get("output_dir", ""); return d.Length > 0 ? d : Path.Combine(AppDir, "Output"); }
        set
        {
            var old = OutputDir;
            Set("output_dir", value);
            if (OutputDir != old) OutputDirChanged?.Invoke(old, OutputDir);
        }
    }

    /// <summary>Whether results can go to a folder. The general output folder is created when it is first needed.</summary>
    public static bool HasFolder(string folder)
    {
        if (Directory.Exists(folder)) return true;
        if (folder != OutputDir) return false;
        try { Directory.CreateDirectory(folder); return true; }
        catch (Exception e) when (IsIo(e) || e is ArgumentException or NotSupportedException) { return false; }
    }

    /// <summary>The key combination of every tab; "" for none.</summary>
    public static string[] Shortcuts
    {
        get { var s = Section("shortcuts"); return Shortcut.Clean(Enumerable.Range(0, 6).Select(i => Get(s, $"tab_{i + 1}", Shortcut.Default(i)))); }
        set { var s = Section("shortcuts"); for (int i = 0; i < value.Length; i++) s[$"tab_{i + 1}"] = value[i]; }
    }

    private static bool IsIo(Exception e) => e is IOException or UnauthorizedAccessException;
}

/// <summary>Messages for the debug log at the bottom of the main window.</summary>
public static class Log
{
    public static event Action<string>? Written;
    public static void Write(string message) => Written?.Invoke($"[{DateTime.Now:HH:mm:ss.fff}] {message}");
}
