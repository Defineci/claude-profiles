using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using ClaudeLauncher.Core;

namespace ClaudeLauncher.UI;

/// <summary>The app's lifetime: tray, main window, periodic status scan and all the "work" actions.</summary>
public class App : Application
{
    public static App Instance;
    public static bool Quitting;

    public TrayController Tray;
    MainWindow _main;
    readonly bool _startMinimized;
    DispatcherTimer _poll;
    bool _syncing;

    // ---- Updates ----
    public UpdateInfo Update;          // result of the last successful check
    public string UpdateError;         // why the last check failed (null = ok)
    public bool UpdateBusy;
    /// <summary>The installer has been started; this copy is about to be closed by it and replaced by the new version.</summary>
    public bool UpdateInstalling;
    public int UpdateProgress;

    public App(bool startMinimized)
    {
        Instance = this;
        _startMinimized = startMinimized;
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Theme.Install(this);
    }

    /// <summary>Tells WPF which language the texts are in, so Chinese, Japanese and Korean pick the right fonts and glyph shapes.</summary>
    static void UseTextLanguage()
    {
        try
        {
            FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
                new FrameworkPropertyMetadata(System.Windows.Markup.XmlLanguage.GetLanguage(Loc.CultureTag(Loc.Language))));
        }
        catch (Exception ex) { Log.Write("Could not set the text language: " + ex.Message); }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            Settings.Reload();
            Log.Write("App started (" + AppPaths.Version + ")");
            UseTextLanguage();
            Tray = new TrayController();
            StartupManager.RepairIfNeeded();
            BackgroundInit();

            _poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
            _poll.Tick += async (s, ev) => await PollTick();
            _poll.Start();

            if (!_startMinimized) OpenMain();
        }
        catch (Exception ex)
        {
            Log.Write("Startup error: " + ex);
            MessageBox.Show(Loc.T("An error occurred while starting the app:\n", "Uygulama başlatılırken hata oluştu:\n") + ex.Message + Loc.T("\n\nDetails: ", "\n\nAyrıntı: ") + AppPaths.LogFile,
                AppPaths.AppName, MessageBoxButton.OK, MessageBoxImage.Error);
            Quit();
        }
    }

    /// <summary>At startup, in the background: skills folder, pending zips, repairing the bridge path, status scan.</summary>
    void BackgroundInit()
    {
        Task.Run(() =>
        {
            try
            {
                SkillLibrary.EnsureDir();
                SkillLibrary.ImportPendingZips();
                if (Settings.Current.BridgeEnabled) SyncService.ApplyBridgeToAll(s => Log.Write("[startup] " + s));
                ProfileManager.Poll();
            }
            catch (Exception ex) { Log.Write("Startup tasks error: " + ex.Message); }
        });
    }

    async Task PollTick()
    {
        try
        {
            await Task.Run(() => ProfileManager.Poll());
            if (Settings.Current.CheckUpdates && !UpdateBusy && UpdateDue()) await CheckForUpdatesAsync(false);
            if (Tray != null && !Tray.Panel.KeepOpen) Tray.Panel.RefreshContent();
            if (_main != null && _main.IsVisible) _main.Tick();
        }
        catch (Exception ex) { Log.Write("Status scan error: " + ex.Message); }
    }

    // ---------------- Window ----------------

    /// <summary>The main window, for use as a dialog owner (null if it is not visible).</summary>
    public Window Owner { get { return (_main != null && _main.IsVisible) ? _main : null; } }

    public void OpenMain(string page = null)
    {
        if (_main == null) _main = new MainWindow();
        if (page != null) _main.Navigate(page);
        if (!_main.IsVisible) _main.Show();
        if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal;
        _main.Activate();
        _main.Topmost = true;      // bring-to-front trick
        _main.Topmost = false;
        _main.Focus();
    }

    public void RefreshUi()
    {
        if (Tray != null) Tray.Panel.RefreshContent();
        if (_main != null && _main.IsVisible) _main.RefreshCurrent();
    }

    // ---------------- Actions ----------------

    public void StartProfile(int n)
    {
        var err = ProfileManager.Start(n);
        if (err != null) Dialogs.Info(Owner, Loc.T("Could not open Claude", "Claude açılamadı"), err);
        else ScheduleQuickPoll();
    }

    /// <summary>Updates the status dot shortly after a profile is opened.</summary>
    public void ScheduleQuickPoll()
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        t.Tick += async (s, e) => { t.Stop(); await PollTick(); };
        t.Start();
    }

    public async void AddProfile()
    {
        try
        {
            int n = await Task.Run(() => ProfileManager.Create());
            var err = ProfileManager.Start(n);
            if (err != null) Dialogs.Info(Owner, Loc.T("Could not open Claude", "Claude açılamadı"), err);
            RefreshUi();
            ScheduleQuickPoll();
        }
        catch (Exception ex)
        {
            Log.Write("Add profile error: " + ex);
            Dialogs.Info(Owner, Loc.T("Could not add the profile", "Profil eklenemedi"), ex.Message);
        }
    }

    /// <summary>Applies the settings/bridge to the profiles. Returns null if cancelled or already running.</summary>
    public async Task<SyncResult> RunSyncAsync(Window owner, Action<string> progress)
    {
        if (_syncing) return null;
        _syncing = true;
        try
        {
            int open = ProfileManager.RunningNumbers().Count;
            if (open > 0)
            {
                var ok = Dialogs.Confirm(owner ?? Owner, Loc.T("Sync", "Senkronla"),
                    Loc.T("", "Açık olan ") + open + Loc.T(" open Claude profile(s) will be closed, their settings refreshed and then reopened.\nContinue?", " Claude profili kapatılacak, ayarlar yenilenip tekrar açılacak.\nDevam edilsin mi?"), Loc.T("Continue", "Devam"), false);
                if (!ok) return null;
            }
            Action<string> marshal = null;
            if (progress != null) marshal = s => Dispatcher.BeginInvoke(new Action(() => progress(s)));
            var res = await Task.Run(() => SyncService.RunAll(marshal));
            RefreshUi();
            ScheduleQuickPoll();
            return res;
        }
        catch (Exception ex)
        {
            Log.Write("Sync error: " + ex);
            return new SyncResult { Ok = false, Message = ex.Message };
        }
        finally { _syncing = false; }
    }

    /// <summary>Version called from the tray: shows a balloon notification when finished.</summary>
    public async void RunSync()
    {
        var res = await RunSyncAsync(null, null);
        if (res == null) return;
        Tray.Balloon(AppPaths.AppName, res.Ok ? Loc.T("Sync finished: ", "Senkron tamamlandı: ") + res.Message : Loc.T("Sync error: ", "Senkron hatası: ") + res.Message);
    }

    public async void StopAllProfiles()
    {
        try
        {
            var running = ProfileManager.RunningNumbers();
            if (running.Count == 0) { Tray.Balloon(AppPaths.AppName, Loc.T("There are no open Claude profiles.", "Açık Claude profili yok.")); return; }
            if (!Dialogs.Confirm(Owner, Loc.T("Close all profiles", "Tüm profilleri kapat"),
                running.Count + Loc.T(" open Claude profile(s) will be closed. Unsaved text may be lost.", " açık Claude profili kapatılacak. Kaydedilmemiş yazılar kaybolabilir."), Loc.T("Close", "Kapat"), true)) return;
            await Task.Run(() => ProfileManager.StopAll());
            RefreshUi();
        }
        catch (Exception ex) { Log.Write("Close-all error: " + ex.Message); }
    }

    /// <summary>"Start with Windows" option. Returns the message on error.</summary>
    public string SetStartup(bool on)
    {
        var err = StartupManager.Set(on);
        if (err != null) Dialogs.Info(Owner, Loc.T("Could not change the startup setting", "Başlangıç ayarı değiştirilemedi"), err);
        return err;
    }

    /// <summary>Starts a fresh copy of the app (it waits for this one to exit) and quits. Used after a language change.</summary>
    static bool UpdateDue()
    {
        DateTime last;
        if (!DateTime.TryParse(Settings.Current.LastUpdateCheck, null, System.Globalization.DateTimeStyles.RoundtripKind, out last)) return true;
        return (DateTime.UtcNow - last.ToUniversalTime()).TotalHours >= 6;
    }

    /// <summary>Asks GitHub for the newest release. manual = the person pressed the button (no balloon needed).</summary>
    public async Task CheckForUpdatesAsync(bool manual)
    {
        if (UpdateBusy) return;
        UpdateBusy = true;
        UpdateProgress = 0;
        if (manual) RefreshUi();
        try
        {
            string err = null;
            var info = await Task.Run(() => { string e; var r = UpdateService.Check(out e); err = e; return r; });
            Settings.Current.LastUpdateCheck = DateTime.UtcNow.ToString("o");
            Settings.Save();
            UpdateError = info == null ? (err ?? "unknown error") : null;
            if (info != null) Update = info;
            if (info != null && info.Newer && Settings.Current.NotifiedVersion != info.Tag)
            {
                Settings.Current.NotifiedVersion = info.Tag;
                Settings.Save();
                if (Tray != null)
                    Tray.Balloon(AppPaths.AppName, Loc.T("Update available: ", "Güncelleme var: ") + info.Tag + Loc.T(". Open the app to install it.", ". Kurmak için uygulamayı aç."));
            }
        }
        catch (Exception ex) { UpdateError = ex.Message; Log.Write("Update check error: " + ex.Message); }
        finally { UpdateBusy = false; }
        RefreshUi();
    }

    /// <summary>Installed copy: downloads the setup and runs it silently. Portable copy: opens the release page.</summary>
    public async void InstallUpdate()
    {
        var u = Update;
        if (u == null || !u.Newer || UpdateBusy) return;
        try
        {
            if (!UpdateService.IsInstalledCopy() || string.IsNullOrEmpty(u.SetupUrl))
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(u.PageUrl) { UseShellExecute = true });
                return;
            }
            if (!Dialogs.Confirm(Owner, Loc.T("Update", "Güncelle"),
                    Loc.T("Version ", "Sürüm ") + u.Tag + Loc.T(" will be downloaded and installed, then the app restarts.\n\nOpen Claude windows stay open, but you may need to reopen them so the skill bridge reconnects.",
                          " indirilip kurulacak, sonra uygulama yeniden başlayacak.\n\nAçık Claude pencereleri kapanmaz; ancak skill köprüsünün yeniden bağlanması için pencereleri yeniden açman gerekebilir."),
                    Loc.T("Update now", "Şimdi güncelle"))) return;

            UpdateBusy = true;
            UpdateProgress = 0;
            RefreshUi();
            var err = await Task.Run(() => UpdateService.DownloadAndRun(u, p => UpdateProgress = p));
            UpdateBusy = false;
            if (err != null)
            {
                Dialogs.Info(Owner, Loc.T("Update failed", "Güncelleme başarısız"), err);
                RefreshUi();
                return;
            }
            // The installer (running without a window) closes this copy, replaces the exe and starts the new version.
            // Until then the window stays on screen saying so. The tray icon goes now, so no ghost icon is left behind.
            UpdateBusy = true;
            UpdateInstalling = true;
            try { if (Tray != null) Tray.Dispose(); } catch { }
            RefreshUi();
            var guard = new DispatcherTimer { Interval = TimeSpan.FromSeconds(90) };
            guard.Tick += (s, ev) =>
            {
                guard.Stop();
                UpdateBusy = false;
                UpdateInstalling = false;
                Log.Write("update: the installer did not close the app within 90 seconds");
                Dialogs.Info(Owner, Loc.T("Update", "Güncelleme"),
                    Loc.T("The update did not finish. The app closes now: start it again and retry; if it keeps failing, download the newest Setup from the GitHub releases page.",
                          "Güncelleme tamamlanmadı. Uygulama şimdi kapanacak: yeniden aç ve tekrar dene; yine olmazsa GitHub sürümler sayfasından en yeni Setup dosyasını indir."));
                Quit();
            };
            guard.Start();
        }
        catch (Exception ex)
        {
            UpdateBusy = false;
            Log.Write("Update install error: " + ex);
            Dialogs.Info(Owner, Loc.T("Update failed", "Güncelleme başarısız"), ex.Message);
        }
    }

    public void Restart()
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(AppPaths.ExePath, "--restart") { UseShellExecute = false }); }
        catch (Exception e) { Log.Write("Restart error: " + e.Message); return; }
        Quit();
    }

    public void Quit()
    {
        Quitting = true;
        try { if (Tray != null) Tray.Dispose(); } catch { }
        try { Shutdown(); } catch { }
    }
}
