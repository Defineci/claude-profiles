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
        gen.Margin = new Thickness(0, 0, 10, 0);
        copy.Margin = new Thickness(0, 0, 10, 0);
        _note = Ui.Muted(_building ? Loc.T("Preparing report…", "Rapor hazırlanıyor…") : "", 13, false);
        _note.Margin = new Thickness(6, 0, 0, 0);
        var bar = new StackPanel { Orientation = Orientation.Horizontal };
        bar.Children.Add(gen);
        bar.Children.Add(copy);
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
