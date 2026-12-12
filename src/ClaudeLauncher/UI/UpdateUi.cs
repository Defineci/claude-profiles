using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using ClaudeLauncher.Core;

namespace ClaudeLauncher.UI;

/// <summary>The two places where updates show up: a banner on the Profiles page and a card on the Settings page.</summary>
public static class UpdateUi
{
    static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (System.Exception e) { Log.Write("Could not open link: " + e.Message); }
    }

    static string Progress(App a)
    {
        if (a.UpdateInstalling) return Loc.T("Installing the update… the app restarts by itself in a few seconds.", "Güncelleme kuruluyor… uygulama birkaç saniye içinde kendiliğinden yeniden açılır.");
        return a.UpdateProgress > 0
            ? Loc.T("Downloading… ", "İndiriliyor… ") + a.UpdateProgress + "%"
            : Loc.T("Working…", "Çalışıyor…");
    }

    /// <summary>Shown on top of the Profiles page when a newer version exists; null otherwise.</summary>
    public static UIElement Banner()
    {
        var a = App.Instance;
        var u = a.Update;
        if (u == null || !u.Newer) return null;

        var text = Ui.Col(
            Ui.Text(Loc.T("Update available: ", "Güncelleme var: ") + u.Tag, 14, null, true),
            Ui.Muted(a.UpdateBusy ? Progress(a) : Loc.T("You are on ", "Şu an ") + AppPaths.Version + Loc.T(". Install the new version to get the latest fixes.", " sürümündesin. Son düzeltmeler için yenisini kur.")));
        var icon = Ui.Icon(Theme.GRefresh, 18, Theme.Ok);
        icon.Margin = new Thickness(0, 0, 12, 0);

        var install = Ui.Btn(UpdateService.IsInstalledCopy() ? Loc.T("Update now", "Şimdi güncelle") : Loc.T("Download", "İndir"), () => a.InstallUpdate(), null, "BtnPrimary");
        install.IsEnabled = !a.UpdateBusy;
        install.Margin = new Thickness(0, 0, 8, 0);
        var notes = Ui.Btn(Loc.T("What's new", "Neler yeni"), () => OpenUrl(u.PageUrl));

        var buttons = Ui.Row(install, notes);
        buttons.VerticalAlignment = VerticalAlignment.Center;
        var dock = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Right);
        dock.Children.Add(buttons);
        dock.Children.Add(Ui.Row(icon, text));

        var card = Ui.Card(dock);
        card.BorderBrush = Theme.Ok;
        return card;
    }

    /// <summary>The "Updates" card on the Settings page.</summary>
    public static UIElement SettingsCard()
    {
        var a = App.Instance;
        var u = a.Update;
        string status;
        if (a.UpdateBusy) status = Progress(a);
        else if (u == null) status = a.UpdateError != null ? Loc.T("Could not check: ", "Kontrol edilemedi: ") + a.UpdateError : Loc.T("Not checked yet.", "Henüz kontrol edilmedi.");
        else if (u.Newer) status = Loc.T("Update available: ", "Güncelleme var: ") + u.Tag;
        else status = Loc.T("You have the latest version.", "En son sürümü kullanıyorsun.");

        var check = Ui.Btn(Loc.T("Check now", "Şimdi denetle"), () => { var t = a.CheckForUpdatesAsync(true); }, Theme.GRefresh);
        check.IsEnabled = !a.UpdateBusy;
        check.Margin = new Thickness(0, 0, 8, 0);
        var buttons = Ui.Row(check);
        if (u != null && u.Newer)
        {
            var install = Ui.Btn(UpdateService.IsInstalledCopy() ? Loc.T("Update now", "Şimdi güncelle") : Loc.T("Download", "İndir"), () => a.InstallUpdate(), null, "BtnPrimary");
            install.IsEnabled = !a.UpdateBusy;
            install.Margin = new Thickness(0, 0, 8, 0);
            buttons.Children.Add(install);
        }

        var row = Ui.SettingRow(Loc.T("Updates", "Güncellemeler"), AppPaths.Version + "  ·  " + status, buttons);
        var auto = Ui.SettingRow(Loc.T("Check for updates automatically", "Güncellemeleri otomatik denetle"),
            Loc.T("Looks at the project's GitHub page when the app starts. Nothing about you is sent.", "Uygulama açılırken projenin GitHub sayfasına bakar. Senin hakkında hiçbir bilgi gönderilmez."),
            Ui.Toggle(Settings.Current.CheckUpdates, v => { Settings.Current.CheckUpdates = v; Settings.Save(); }));
        return Ui.Card(Ui.Col(row, Ui.Divider(14), auto));
    }
}
