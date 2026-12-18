using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace FileNexus.App;

public partial class App : Application
{
    public static readonly string Version =
        typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

    /// <summary>Set in the project file, the only place with the year.</summary>
    public static readonly string Copyright = typeof(App).Assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()!.Copyright;

    private Mutex? _single;
    private RegisteredWaitHandle? _shown;
    private bool _crashed;

    static App() => ToolTipService.InitialShowDelayProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(250));

    public App() => Loc.Changed += () => Resources["DropHint"] = Loc.Tr("TagDropZone", "Drop to load the file!");

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, x) => { x.Handled = true; Crash(x.Exception); };

        AppConfig.Load();
        Themes.Apply(AppConfig.Get("theme", "auto"));
        Themes.WatchSystem();
        Loc.Use(AppConfig.Get("language", Loc.Detect()));

        bool first;
        EventWaitHandle show;
        try
        {
            _single = new Mutex(true, @"Local\FileNexusSuite.v2", out first);
            show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\FileNexusSuite.v2.show");
        }
        catch (UnauthorizedAccessException)
        {
            // the program is open already, started as administrator: it cannot be reached from here
            Shutdown();
            return;
        }
        if (!first)
        {
            // the window that is there already, perhaps only in the notification area, comes to the front
            AllowSetForegroundWindow(-1);
            show.Set();
            Shutdown();
            return;
        }
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
        _shown = ThreadPool.RegisterWaitForSingleObject(show, (_, _) => Dispatcher.BeginInvoke(window.ShowAgain), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    private static string T(string source) => Loc.Tr("FileNexusSuite", source);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(int process);

    private void Crash(Exception error)
    {
        if (_crashed) return;
        _crashed = true;
        var folder = Path.Combine(AppConfig.AppDir, "logs");
        var file = Path.Combine(folder, $"crash_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.log");
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(file, $"File Nexus Suite v{Version}\n{Environment.OSVersion}\n\n{error}");
            foreach (var old in Directory.GetFiles(folder, "crash_*.log").OrderDescending(StringComparer.Ordinal).Skip(3)) File.Delete(old);   // names sort by time
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { file = "-"; }
        MessageDialog.Show(null, "error", T("Unexpected Error"), $"{T("An error occurred and the program will exit.")}\n\n{error.Message}\n\n{T("Log saved at:")}\n{file}");
        Shutdown(1);
    }

    /// <summary>Puts the font of the current language first, so shared Han characters get the right shapes.</summary>
    public static void ApplyLanguageTo(Window w)
    {
        var first = Loc.Language switch
        {
            "ja" => "Yu Gothic UI, ", "zh_cn" => "Microsoft YaHei UI, ", "zh_tw" => "Microsoft JhengHei UI, ", _ => "",
        };
        w.FontFamily = new FontFamily($"Segoe UI Variable Text, Segoe UI, {first}Malgun Gothic, Yu Gothic UI, Microsoft YaHei UI, Microsoft JhengHei UI");
        w.Language = XmlLanguage.GetLanguage(Loc.Language switch { "zh_cn" => "zh-CN", "zh_tw" => "zh-TW", var l => l });
    }
}
