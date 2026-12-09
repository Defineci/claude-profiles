using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ClaudeLauncher.Core;

namespace ClaudeLauncher.UI.Pages;

public class SyncPage : PageBase
{
    TextBox _log;
    TextBlock _status;
    Button _run;
    bool _running;
    string _lastLog = "";
    string _lastStatus = "";
    bool _lastOk = true;
    bool _isPreview;

    public SyncPage() : base(Loc.T("Sync", "Senkron"), Loc.T("Copies settings and extensions from main Claude to the other accounts.", "Ana Claude'daki ayarları ve eklentileri diğer hesaplara kopyalar.")) { }

    protected override void Build()
    {
        var what = Ui.Col(
            Ui.Text(Loc.T("What gets copied?", "Neler kopyalanır?"), 15, null, true),
            Bullet(Loc.T("MCP servers and settings from main Claude (claude_desktop_config.json): ADDED to each profile; a profile's own servers are not deleted", "Ana Claude'daki MCP sunucuları ve ayarlar (claude_desktop_config.json): profile EKLENİR, profilin kendi sunucuları silinmez")),
            Bullet(Loc.T("The list on the \"MCP servers\" page is written to every profile", "\"MCP sunucuları\" sayfasındaki liste her profile yazılır")),
            Bullet(Loc.T("Desktop extensions and extension settings", "Masaüstü uzantıları ve uzantı ayarları")),
            Bullet(Loc.T("General settings (config.json) — account, session and identity info is deliberately skipped", "Genel ayarlar (config.json) — hesap, oturum ve kimlik bilgileri bilerek atlanır")),
            Bullet(Loc.T("The skill bridge is re-added to each profile's settings", "Skill köprüsü, her profilin ayarına yeniden eklenir")));
        what.Children[0].SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 8));

        var reopen = Ui.SettingRow(Loc.T("Reopen profiles after sync", "Senkrondan sonra profilleri yeniden aç"),
            Loc.T("Profiles that were closed for the sync reopen automatically when it finishes.", "Senkron sırasında kapatılan profiller işlem bitince otomatik açılır."),
            Ui.Toggle(Settings.Current.ReopenAfterSync, v => { Settings.Current.ReopenAfterSync = v; Settings.Save(); }));
        reopen.Margin = new Thickness(0, 4, 0, 0);

        _run = Ui.Btn(_running ? Loc.T("Working…", "Çalışıyor…") : Loc.T("Sync now", "Şimdi senkronla"), Run, Theme.GSync, "BtnPrimary");
        _run.IsEnabled = !_running;
        _run.Margin = new Thickness(0, 0, 10, 0);
        var preview = Ui.Btn(Loc.T("Preview changes", "Değişiklikleri önizle"), Preview, Theme.GSearch);
        preview.IsEnabled = !_running;
        preview.ToolTip = Loc.T("Shows what a sync would change. Nothing is changed and no Claude window is closed.", "Senkronun neleri değiştireceğini gösterir. Hiçbir şey değişmez, hiçbir Claude penceresi kapanmaz.");
        _status = Ui.Text(_lastStatus, 13, _lastOk ? Theme.Ok : Theme.Danger, false, true);
        _status.Margin = new Thickness(16, 0, 0, 0);
        var runRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        runRow.Children.Add(_run);
        runRow.Children.Add(preview);
        runRow.Children.Add(_status);

        var warn = Ui.Muted(Loc.T("Open Claude windows are closed during the sync. Finish any unsaved writing first.", "Açık olan Claude pencereleri senkron sırasında kapatılır. Kaydedilmemiş yazıların varsa önce onları tamamla."));
        warn.Margin = new Thickness(0, 0, 0, 12);

        Add(Ui.Card(Ui.Col(what, Ui.Divider(14), reopen, Ui.Divider(14), warn, runRow)));

        _log = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = Theme.MonoFont,
            FontSize = 12,
            Height = 220,
            Text = _lastLog
        };
        var logTitle = Ui.Text(_isPreview ? Loc.T("Preview (nothing was changed)", "Önizleme (hiçbir şey değişmedi)") : Loc.T("Last operation log", "Son işlem kaydı"), 14, null, true);
        logTitle.Margin = new Thickness(0, 0, 0, 8);
        Add(Ui.Card(Ui.Col(logTitle, _log)));
    }

    static UIElement Bullet(string text)
    {
        var t = Ui.Muted("•  " + text, 13);
        t.Margin = new Thickness(0, 3, 0, 3);
        return t;
    }

    async void Preview()
    {
        if (_running) return;
        _running = true;
        Refresh();
        try
        {
            var lines = await Task.Run(() => SyncService.Plan());
            _lastLog = string.Join(Environment.NewLine, lines);
            _lastOk = true;
            _lastStatus = Loc.T("Preview only: nothing was changed.", "Yalnızca önizleme: hiçbir şey değişmedi.");
        }
        catch (Exception e) { _lastOk = false; _lastLog = ""; _lastStatus = Loc.T("Error: ", "Hata: ") + e.Message; }
        finally { _running = false; _isPreview = true; }
        Refresh();
    }

    async void Run()
    {
        if (_running) return;
        _running = true;
        _isPreview = false;
        _lastLog = "";
        _lastStatus = "";
        Refresh();
        try
        {
            var res = await App.Instance.RunSyncAsync(Window.GetWindow(this), line =>
            {
                _lastLog += line + Environment.NewLine;
                if (_log != null) { _log.Text = _lastLog; _log.ScrollToEnd(); }
            });
            if (res == null) { _lastStatus = ""; }
            else { _lastOk = res.Ok; _lastStatus = res.Ok ? Loc.T("Finished: ", "Tamamlandı: ") + res.Message : Loc.T("Error: ", "Hata: ") + res.Message; }
        }
        catch (Exception e) { _lastOk = false; _lastStatus = Loc.T("Error: ", "Hata: ") + e.Message; }
        finally { _running = false; }
        Refresh();
    }
}
