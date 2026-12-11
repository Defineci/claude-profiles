using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using ClaudeLauncher.Core;
using Microsoft.Win32;

namespace ClaudeLauncher.UI.Pages;

public class SettingsPage : PageBase
{
    public SettingsPage() : base(Loc.T("Settings", "Ayarlar"), Loc.T("Folders, Claude location and startup behavior.", "Klasörler, Claude konumu ve başlangıç davranışı.")) { }

    protected override void Build()
    {
        // ---- Language ----
        var lang = Ui.SettingRow(Loc.T("Language", "Dil"),
            Loc.T("Starts as the language you picked in the setup. The app restarts to apply a change.", "Kurulumda seçtiğin dille başlar. Değişiklik için uygulama yeniden başlar."),
            LanguageDropdown());
        Add(Ui.Card(lang));

        // ---- Locations ----
        var folder = Ui.SettingRow(Loc.T("Profile folder", "Profil klasörü"),
            Settings.Root,
            Ui.Row(Btn(Loc.T("Change…", "Değiştir…"), ChangeRoot), Btn(Loc.T("Open", "Aç"), OpenRoot)));

        var exe = ClaudeLocator.FindExe();
        var manual = !string.IsNullOrWhiteSpace(Settings.Current.ClaudeExe);
        var claude = Ui.SettingRow(Loc.T("Claude app", "Claude uygulaması"),
            (exe ?? Loc.T("Not found", "Bulunamadı")) + (manual ? Loc.T("   (chosen manually)", "   (elle seçildi)") : (exe != null ? Loc.T("   (automatic)", "   (otomatik)") : "")),
            Ui.Row(Btn(Loc.T("Browse…", "Seç…"), PickClaude), Btn(Loc.T("Find automatically", "Otomatik bul"), AutoFind)));

        Add(Ui.Card(Ui.Col(folder, Ui.Divider(14), claude)));

        // ---- Startup ----
        var startup = Ui.SettingRow(Loc.T("Start with Windows", "Windows ile başlat"),
            Loc.T("The app starts in the background (system tray) when the computer turns on. It shows up in Task Manager > Startup apps.", "Bilgisayar açılınca uygulama arka planda (görev çubuğunda) başlar. Görev Yöneticisi > Başlangıç uygulamaları listesinde görünür."),
            Ui.Toggle(StartupManager.IsEnabled(), v => { App.Instance.SetStartup(v); }));
        var startCol = Ui.Col(startup);

        var legacy = StartupManager.LegacyShortcutPath();
        if (legacy != null)
        {
            var row = Ui.SettingRow(Loc.T("Old launcher found", "Eski PowerShell başlatıcısı bulundu"),
                Loc.T("An old launcher shortcut (\"ClaudeBaslatici\") is still in your Startup folder. If both run, you will see two tray icons.", "Başlangıç klasöründe eski \"ClaudeBaslatici\" kısayolu duruyor. İkisi birden çalışırsa görev çubuğunda iki simge görürsün."),
                Btn(Loc.T("Remove shortcut", "Kısayolu kaldır"), RemoveLegacy));
            row.Margin = new Thickness(0, 0, 0, 0);
            startCol.Children.Add(Ui.Divider(14));
            startCol.Children.Add(row);
        }
        Add(Ui.Card(startCol));

        // ---- Per-profile choice ----
        var perProfile = Ui.SettingRow(Loc.T("Choose MCP servers and skills per profile", "MCP sunucularını ve skill'leri profil profil seç"),
            Loc.T("Off: every MCP server and skill is available in all profiles. On: each one on the MCP servers and Skill library pages gets a \"Profiles\" chip so you can pick where it is used. Your picks are remembered when you turn this off.",
                  "Kapalı: tüm MCP sunucuları ve skill'ler bütün profillerde kullanılır. Açık: MCP sunucuları ve Skill kütüphanesi sayfalarındaki her öğede bir \"Profiller\" etiketi çıkar; nerede kullanılacağını seçersin. Kapatırsan seçimlerin hatırlanır."),
            Ui.Toggle(Settings.Current.PerProfileChoice, SetPerProfile));
        Add(Ui.Card(perProfile));

        // ---- Install note (only in copies that have a report address built in) ----
        if (ReportSender.Configured)
        {
            var note = Ui.SettingRow(Loc.T("Tell the developer about this install", "Bu kurulumu geliştiriciye bildir"),
                Loc.T("Sends one anonymous note, once: app version, Windows version and language. Nothing else, and never again.",
                      "Tek bir anonim not gönderir, bir kez: uygulama sürümü, Windows sürümü ve dil. Başka bir şey yok, bir daha da gönderilmez."),
                Ui.Toggle(Settings.Current.SendInstallNote, SetInstallNote));
            Add(Ui.Card(note));
        }

        // ---- Updates ----
        Add(UpdateUi.SettingsCard());

        // ---- Appearance ----
        var recent = MinutesBox(Settings.Current.RecentMinutes, v => Settings.Current.RecentMinutes = v);
        var older = MinutesBox(Settings.Current.OlderMinutes, v => Settings.Current.OlderMinutes = v);
        var boxes = Ui.Row(Ui.Muted(Loc.T("red:", "kırmızı:"), 12.5, false), recent, Ui.Muted(Loc.T("min   orange:", "dk   turuncu:"), 12.5, false), older, Ui.Muted(Loc.T("min", "dk"), 12.5, false));
        foreach (FrameworkElement c in boxes.Children) c.Margin = new Thickness(0, 0, 8, 0);
        var dots = Ui.SettingRow(Loc.T("Last-used indicator", "Son kullanım göstergesi"),
            Loc.T("The dot on a closed profile: red for the first while, then orange, then it disappears.", "Kapanan profilin köşesindeki nokta: ilk süre kırmızı, sonra turuncu, ardından kaybolur."), boxes);
        Add(Ui.Card(dots));

        // ---- About ----
        var about = Ui.SettingRow(AppPaths.AppName + " " + AppPaths.Version,
            Loc.T("Settings and log folder: ", "Ayar ve log klasörü: ") + AppPaths.DataDir,
            Btn(Loc.T("Open folder", "Klasörü aç"), () => Open(AppPaths.DataDir)));
        Add(Ui.Card(about));
    }

    static Button Btn(string text, Action a, string style = "BtnGhost")
    {
        var b = Ui.Btn(text, a, null, style);
        b.Margin = new Thickness(0, 0, 8, 0);
        return b;
    }

    /// <summary>A button that opens a small themed list (English / Türkçe), like a drop-down box.</summary>
    UIElement LanguageDropdown()
    {
        var label = new StackPanel { Orientation = Orientation.Horizontal };
        label.Children.Add(Ui.Text(Loc.IsTurkish ? "Türkçe" : "English", 13));
        var chevron = Ui.Icon("\uE70D", 11, Theme.Muted);
        chevron.Margin = new Thickness(12, 2, 0, 0);
        label.Children.Add(chevron);

        var btn = new Button { Style = Theme.Style("BtnGhost"), Content = label, MinWidth = 150 };
        var menu = new DropMenu(btn);
        btn.Click += (s, e) => menu.Toggle(() => new List<DropItem>
        {
            new DropItem { Text = "English", Checked = Loc.Language == Loc.English, Click = () => SetLanguage(Loc.English) },
            new DropItem { Text = "Türkçe", Checked = Loc.Language == Loc.Turkish, Click = () => SetLanguage(Loc.Turkish) }
        });
        return btn;
    }

    async void SetInstallNote(bool on)
    {
        Settings.Current.InstallNoteAsked = true;
        Settings.Current.SendInstallNote = on;
        Settings.Save();
        if (on) await App.Instance.SendInstallNoteNow();
    }

    async void SetPerProfile(bool on)
    {
        Settings.Current.PerProfileChoice = on;
        Settings.Save();
        var errors = await Task.Run(() =>
        {
            var e = McpLibrary.ApplyToAll();
            if (Settings.Current.BridgeEnabled) e.AddRange(SyncService.ApplyBridgeToAll(null));
            return e;
        });
        var msg = on
            ? Loc.T("Done. Open the MCP servers or Skill library page: every item now has a \"Profiles\" chip. By default everything stays on for all profiles until you change it.\n\nClose Claude windows and reopen them to apply.",
                    "Tamam. MCP sunucuları ya da Skill kütüphanesi sayfasını aç: her öğede artık bir \"Profiller\" etiketi var. Sen değiştirene kadar her şey tüm profillerde açık kalır.\n\nUygulamak için Claude pencerelerini kapatıp yeniden aç.")
            : Loc.T("Done. Every MCP server and skill is available in all profiles again. Your earlier picks are remembered if you turn this back on.\n\nClose Claude windows and reopen them to apply.",
                    "Tamam. Tüm MCP sunucuları ve skill'ler yine bütün profillerde kullanılabilir. Tekrar açarsan önceki seçimlerin hatırlanır.\n\nUygulamak için Claude pencerelerini kapatıp yeniden aç.");
        if (errors.Count > 0) msg += "\n\n" + Loc.T("Could not update some profiles: ", "Bazı profiller güncellenemedi: ") + string.Join("; ", errors);
        Dialogs.Info(Window.GetWindow(this), Loc.T("Per-profile choice", "Profil bazlı seçim"), msg);
    }

    void SetLanguage(string code)
    {
        if (Loc.Language == code) return;
        var owner = Window.GetWindow(this);
        // Asked in the language the person is currently reading.
        if (!Dialogs.Confirm(owner, Loc.T("Change language", "Dili değiştir"),
                Loc.T("The app will restart now to apply the new language. Open Claude windows are not closed.", "Yeni dilin uygulanması için uygulama şimdi yeniden başlayacak. Açık Claude pencereleri kapatılmaz."),
                Loc.T("Restart", "Yeniden başlat"))) return;
        Settings.Current.Language = code;
        Settings.Save();
        App.Instance.Restart();
    }

    TextBox MinutesBox(int value, Action<int> set)
    {
        var tb = new TextBox { Width = 54, Text = value.ToString(), TextAlignment = TextAlignment.Center, Padding = new Thickness(4, 6, 4, 6) };
        tb.LostFocus += (s, e) =>
        {
            int v;
            if (int.TryParse(tb.Text.Trim(), out v) && v >= 1 && v <= 1440) { set(v); Settings.Save(); }
            else tb.Text = value.ToString();
        };
        return tb;
    }

    static void Open(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception e) { Log.Write("Could not open folder: " + e.Message); }
    }

    void OpenRoot() { Open(Settings.Root); }

    void ChangeRoot()
    {
        var owner = Window.GetWindow(this);
        var dlg = new OpenFolderDialog { Title = Loc.T("Choose the folder to keep your profiles in", "Profillerin tutulacağı klasörü seç"), InitialDirectory = Settings.Root };
        if (dlg.ShowDialog() != true) return;
        var chosen = dlg.FolderName.TrimEnd('\\', '/');
        if (string.Equals(chosen, Settings.Root, StringComparison.OrdinalIgnoreCase)) return;
        if (!Dialogs.Confirm(owner, Loc.T("Change profile folder", "Profil klasörünü değiştir"),
            Loc.T("Existing profiles are NOT moved; you start empty in the new folder. The old profiles stay in the old folder, and you can switch back at any time.\n\nI recommend closing open Claude windows first.\n\nNew folder:\n", "Mevcut profiller yeni klasöre TAŞINMAZ; yeni klasörde boş başlarsın. Eski profiller eski klasörde durur, istersen ayarı geri alıp onlara dönebilirsin.\n\nAçık Claude pencerelerini önce kapatmanı öneririm.\n\nYeni klasör:\n") + chosen,
            Loc.T("Change", "Değiştir"), false)) return;
        Settings.Current.Root = chosen;
        Settings.Save();
        App.Instance.RefreshUi();
        Refresh();
    }

    void PickClaude()
    {
        var dlg = new OpenFileDialog { Filter = Loc.T("Claude (claude.exe)|*.exe|All files (*.*)|*.*", "Claude (claude.exe)|*.exe|Tüm dosyalar (*.*)|*.*"), Title = Loc.T("Select claude.exe", "Claude.exe dosyasını seç") };
        if (dlg.ShowDialog() != true) return;
        Settings.Current.ClaudeExe = dlg.FileName;
        Settings.Save();
        Icons.ResetClaude();
        App.Instance.RefreshUi();
        Refresh();
    }

    void AutoFind()
    {
        Settings.Current.ClaudeExe = "";
        Settings.Save();
        Icons.ResetClaude();
        var found = ClaudeLocator.FindExe(true);
        if (found == null) Dialogs.Info(Window.GetWindow(this), Loc.T("Claude not found", "Claude bulunamadı"), Loc.T("The Claude desktop app could not be found automatically. Use \"Browse…\" to point to claude.exe manually.", "Claude masaüstü uygulaması otomatik bulunamadı. \"Seç…\" ile claude.exe dosyasını elle göster."));
        App.Instance.RefreshUi();
        Refresh();
    }

    void RemoveLegacy()
    {
        var err = StartupManager.RemoveLegacyShortcut();
        if (err != null) Dialogs.Info(Window.GetWindow(this), Loc.T("Could not remove", "Kaldırılamadı"), err);
        Refresh();
    }
}
