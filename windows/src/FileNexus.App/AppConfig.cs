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
    /// <summary>The settings file is there but could not be opened, so what we hold is not what it says.</summary>
    private static bool _unread;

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
        catch (Exception e) when (IsIo(e)) { _unread = true; }
    }

    public static void Save()
    {
        try
        {
            // a file another program held at the start (a sync folder, a virus scan) is kept before it is replaced
            if (_unread && File.Exists(FilePath)) File.Copy(FilePath, FilePath + ".bad", true);
            _unread = false;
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

    public static T Get<T>(string key, T fallback) => Get(_root, key, fallback);
    public static void Set(string key, JsonNode value) => _root[key] = value;

    /// <summary>Reads a value, ignoring entries of the wrong type.</summary>
    public static T Get<T>(JsonObject from, string key, T fallback) =>
        from[key] is JsonValue v && v.TryGetValue<T>(out var value) ? value : fallback;

    /// <summary>Old and new folder that tabs start with. Tabs that use the old one follow.</summary>
    public static event Action<string, string>? OutputDirChanged;

    /// <summary>Whether the installer has put the program here. Its folder is hidden away then.</summary>
    public static readonly bool Installed = File.Exists(Path.Combine(AppDir, "unins000.exe"));

    /// <summary>Output next to the portable version, a folder in Documents for the installed one.</summary>
    public static readonly string DefaultOutputDir =
        Installed && Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) is { Length: > 0 } documents
            ? Path.Combine(documents, "File Nexus Suite") : Path.Combine(AppDir, "Output");

    /// <summary>Where results go unless a tab has a folder of its own. Setting it to "" restores the default.</summary>
    public static string OutputDir
    {
        get { var d = Get("output_dir", ""); return d.Length > 0 ? d : DefaultOutputDir; }
        set
        {
            var old = TabFolder;
            Set("output_dir", value == DefaultOutputDir ? "" : value);   // the default moves along with the program
            if (TabFolder != old) OutputDirChanged?.Invoke(old, TabFolder);
        }
    }

    /// <summary>Whether results go next to the file they were made from, unless a tab has a folder of its own.</summary>
    public static bool BesideSource
    {
        get => Get("beside_source", false);
        set
        {
            var old = TabFolder;
            Set("beside_source", value);
            if (TabFolder != old) OutputDirChanged?.Invoke(old, TabFolder);
        }
    }

    /// <summary>The folder a tab starts with. "" stands for the folder of each file.</summary>
    public static string TabFolder => BesideSource ? "" : OutputDir;

    /// <summary>Where a save dialog starts for a result made from this file.</summary>
    public static string DialogFolder(string? source) =>
        BesideSource && source != null && Path.GetDirectoryName(source) is { Length: > 0 } own ? own : OutputDir;

    /// <summary>Remembers the folder of a tab, but not the usual one: that may be another one the next time, if the program has been moved.</summary>
    public static void KeepFolder(JsonObject s, string key, string folder)
    {
        if (folder == TabFolder) s.Remove(key); else s[key] = folder;
    }

    /// <summary>Whether closing the window leaves the program running in the notification area.</summary>
    public static bool InTray { get => Get("tray", false); set => Set("tray", value); }

    /// <summary>Whether results can go to a folder. Only the default folder is created when it is first needed:
    /// one the user has chosen and that is gone now may be on a drive that is not connected.</summary>
    public static bool HasFolder(string folder) => Directory.Exists(folder) || folder == DefaultOutputDir && TryCreate(folder);

    public static bool TryCreate(string folder)
    {
        try { Directory.CreateDirectory(folder); return true; }
        catch (Exception e) when (IsIo(e) || e is ArgumentException or NotSupportedException) { return false; }
    }

    /// <summary>Where a dialog should start: the folder, or what is left of the way to it. "" leaves it to Windows.</summary>
    public static string Nearest(string folder)
    {
        if (!Path.IsPathFullyQualified(folder)) return "";
        HasFolder(folder);
        string? path = Path.GetFullPath(folder);   // the dialogs do not take a path with /
        while (path != null && !Directory.Exists(path)) path = Path.GetDirectoryName(path);
        return path ?? "";
    }

    /// <summary>The key combination of every tab; "" for none.</summary>
    public static string[] Shortcuts
    {
        get { var s = Section("shortcuts"); return Shortcut.Clean(Enumerable.Range(0, 7).Select(i => Get(s, $"tab_{i + 1}", Shortcut.Default(i)))); }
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
