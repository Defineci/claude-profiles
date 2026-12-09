using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ClaudeLauncher.Core;

namespace ClaudeLauncher.UI.Pages;

public class DiagnosticsPage : PageBase
{
    TextBox _box;
    TextBlock _note;
    string _report = "";
    bool _building;

    public DiagnosticsPage() : base(Loc.T("Diagnostics", "Tanı"), Loc.T("If something doesn't work, copy the report and attach it to your bug report; it shows what went wrong in one go.", "Bir şey çalışmazsa raporu kopyalayıp bana gönder; tek seferde neyin yanlış gittiğini görebilirim.")) { }

    public override void OnShown()
    {
        base.OnShown();
        if (_report.Length == 0 && !_building) Generate();
    }

    protected override void Build()
    {
        var gen = Ui.Btn(Loc.T("Refresh report", "Raporu yenile"), Generate, Theme.GRefresh, "BtnPrimary");
        var copy = Ui.Btn(Loc.T("Copy", "Kopyala"), CopyReport, Theme.GCopy);
        var logs = Ui.Btn(Loc.T("Open log folder", "Log klasörünü aç"), () =>
        {
            try { Directory.CreateDirectory(AppPaths.DataDir); Process.Start(new ProcessStartInfo(AppPaths.DataDir) { UseShellExecute = true }); }
            catch { }
        }, Theme.GFolder);
        var report = Ui.Btn(Loc.T("Report a problem", "Sorun bildir"), ReportProblem, Theme.GInfo);
        report.ToolTip = Loc.T("Opens the GitHub bug page and copies the report (with your Windows user name hidden) to the clipboard.", "GitHub hata sayfasını açar ve raporu (Windows kullanıcı adın gizlenmiş olarak) panoya kopyalar.");
        gen.Margin = new Thickness(0, 0, 10, 0);
        copy.Margin = new Thickness(0, 0, 10, 0);
        report.Margin = new Thickness(0, 0, 10, 0);
        _note = Ui.Muted(_building ? Loc.T("Preparing report…", "Rapor hazırlanıyor…") : "", 13, false);
        _note.Margin = new Thickness(6, 0, 0, 0);
        var bar = new StackPanel { Orientation = Orientation.Horizontal };
        bar.Children.Add(gen);
        bar.Children.Add(copy);
        bar.Children.Add(report);
        bar.Children.Add(logs);
        bar.Children.Add(_note);
        Add(bar, 12);

        var info = Ui.Muted(Loc.T("The report only contains paths, folder names and setting key names; no account, session or chat information.", "Rapor yalnızca yolları, klasör adlarını ve ayar anahtar adlarını içerir; hesap, oturum veya sohbet bilgisi içermez."));
        Add(info, 12);

        _box = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            FontFamily = Theme.MonoFont,
            FontSize = 12,
            Height = 460,
            Text = _report
        };
        Add(_box);
    }

    async void Generate()
    {
        if (_building) return;
        _building = true;
        if (_note != null) _note.Text = Loc.T("Preparing report…", "Rapor hazırlanıyor…");
        try { _report = await Task.Run(() => Diagnostics.Build()); }
        catch (Exception e) { _report = Loc.T("Could not create the report: ", "Rapor oluşturulamadı: ") + e; }
        finally { _building = false; }
        if (_box != null) _box.Text = _report;
        if (_note != null) _note.Text = "";
    }

    void ReportProblem()
    {
        var owner = Window.GetWindow(this);
        if (_building || _report.Length == 0)
        {
            if (_note != null) _note.Text = Loc.T("The report is still being prepared, try again in a moment.", "Rapor hâlâ hazırlanıyor, birazdan tekrar dene.");
            return;
        }
        var ok = Dialogs.Confirm(owner, Loc.T("Report a problem", "Sorun bildir"),
            Loc.T("This copies the diagnostics report to your clipboard (your Windows user name is replaced with a placeholder) and opens the \"new issue\" page on GitHub.\n\nOn that page, describe what went wrong, then paste the report into the marked box with Ctrl+V. You need a free GitHub account to send it. The report has no chats or account details.",
                  "Tanı raporu panoya kopyalanır (Windows kullanıcı adın yerine bir yer tutucu yazılır) ve GitHub'da \"yeni sorun\" sayfası açılır.\n\nO sayfada neyin yanlış gittiğini yaz, sonra raporu işaretli kutuya Ctrl+V ile yapıştır. Göndermek için ücretsiz bir GitHub hesabı gerekir. Raporda sohbet ya da hesap bilgisi yoktur."),
            Loc.T("Open GitHub", "GitHub'ı aç"), false);
        if (!ok) return;
        try { Clipboard.SetText(IssueReport.Anonymize(_report)); }
        catch (Exception e) { if (_note != null) _note.Text = Loc.T("Could not copy: ", "Kopyalanamadı: ") + e.Message; }
        try { Process.Start(new ProcessStartInfo(IssueReport.NewIssueUrl()) { UseShellExecute = true }); }
        catch (Exception e) { if (_note != null) _note.Text = Loc.T("Could not open the browser: ", "Tarayıcı açılamadı: ") + e.Message; return; }
        if (_note != null) _note.Text = Loc.T("Report copied. Paste it into the GitHub page.", "Rapor kopyalandı. GitHub sayfasına yapıştır.");
    }

    void CopyReport()
    {
        try
        {
            Clipboard.SetText(_report);
            if (_note != null) _note.Text = Loc.T("Copied to the clipboard.", "Panoya kopyalandı.");
        }
        catch (Exception e) { if (_note != null) _note.Text = Loc.T("Could not copy: ", "Kopyalanamadı: ") + e.Message; }
    }
}
