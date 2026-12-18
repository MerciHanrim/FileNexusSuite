using System.Windows;
using System.Windows.Controls;

namespace FileNexus.App;

/// <summary>Staying in the notification area when the window is closed, if the settings say so.</summary>
public partial class MainWindow
{
    private Tray? _tray;
    /// <summary>The program is really to end, not just the window to close.</summary>
    private bool _quit;
    /// <summary>Windows is ending the session: nothing may be asked then.</summary>
    private bool _ending;
    /// <summary>The question whether to quit is open. WPF allows neither showing nor closing the window until it is answered.</summary>
    private bool _asking;

    private void StartTray()
    {
        Application.Current.SessionEnding += (_, _) => _quit = _ending = true;   // never hold up Windows
        Closed += (_, _) => _tray?.Dispose();
        SourceInitialized += (_, _) =>
        {
            _tray = new Tray(this);
            _tray.Opened += ShowAgain;
            NameTray();
            FitTray();
        };
    }

    private void FitTray() { if (_tray != null) _tray.Visible = AppConfig.InTray; }

    private void NameTray()
    {
        if (_tray == null) return;
        _tray.Menu.Items.Clear();
        void Add(string name, Action act)
        {
            var item = new MenuItem { Header = name };
            item.Click += (_, _) => act();
            _tray.Menu.Items.Add(item);
        }
        Add(Loc.Tr("Window", Loc.TrayOpen), ShowAgain);
        _tray.Menu.Items.Add(new Separator());
        Add(T("Quit"), Quit);
    }

    private void Quit()
    {
        if (_asking) return;
        // the question about a running job needs the window: it cannot be brought back once closing has begun
        if (!IsVisible && _panels.Any(p => p.Panel.IsBusy)) ShowAgain();
        _quit = true;
        Close();
        _quit = false;   // only matters if the user has changed their mind
    }

    /// <summary>Brings the window back, from the notification area or from behind other windows.</summary>
    public void ShowAgain()
    {
        if (_asking) return;
        Show();
        if (WindowState == WindowState.Minimized) SystemCommands.RestoreWindow(this);
        Activate();
    }

    /// <returns>False if the window has to close as usual.</returns>
    private bool HideInTray()
    {
        if (_quit || _tray is not { Visible: true }) return false;
        SaveSettings();   // Windows may end the program without asking later
        Hide();
        if (!AppConfig.Get("tray_told", false))
        {
            AppConfig.Set("tray_told", true);
            AppConfig.Save();
            _tray.Tell("File Nexus Suite", Loc.Tr("Window", Loc.TrayStays));
        }
        return true;
    }

    /// <summary>Tells how a job has ended while nobody could see it.</summary>
    public void JobDone(string result, string detail)
    {
        if (!IsVisible && result.Length > 0) _tray?.Tell(result, detail.Length > 0 ? detail : "File Nexus Suite");
    }
}
