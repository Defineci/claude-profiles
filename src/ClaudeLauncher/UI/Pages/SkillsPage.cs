using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClaudeLauncher.Core;
using Microsoft.Win32;

namespace ClaudeLauncher.UI.Pages;

public class SkillsPage : PageBase
{
    string _message = "";
    bool _messageIsError;

    public SkillsPage() : base(Loc.T("Skill library", "Skill kütüphanesi"),
        Loc.T("Add skill zips here once; they become available in all your Claude accounts.", "Skill zip'lerini buraya bir kez ekle; tüm Claude hesaplarında kullanılabilsin."))
    {
        DragOver += (s, e) =>
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        Drop += (s, e) =>
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null) HandleDrop(files);
            e.Handled = true;
        };
    }

    public override void OnShown()
    {
        SkillLibrary.EnsureDir();
        SkillLibrary.ImportPendingZips();
        Refresh();
    }

    protected override void Build()
    {
        BuildBridgeCard();
        BuildToolbar();

        if (!string.IsNullOrEmpty(_message))
        {
            var m = Ui.Text(_message, 13, _messageIsError ? Theme.Danger : Theme.Ok, false, true);
            Add(m, 12);
        }

        var skills = SkillLibrary.List();
        if (skills.Count == 0)
        {
            var empty = Ui.Col(
                Ui.Icon(Theme.GLibrary, 30, Theme.Muted),
                Ui.Text(Loc.T("The library is empty", "Kütüphane boş"), 16, null, true),
                Ui.Muted(Loc.T("Drag a skill zip onto this window, or use the \"Add zip\" button above. The zip must contain a folder with a SKILL.md.", "Bir skill zip dosyasını bu pencereye sürükleyip bırak, ya da yukarıdaki \"Zip ekle\" düğmesini kullan. Zip'in içinde SKILL.md olan bir klasör bulunmalı.")));
            foreach (FrameworkElement c in empty.Children) { c.HorizontalAlignment = HorizontalAlignment.Center; c.Margin = new Thickness(0, 4, 0, 4); }
            ((TextBlock)empty.Children[2]).TextAlignment = TextAlignment.Center;
            ((TextBlock)empty.Children[2]).MaxWidth = 520;
            var card = Ui.Card(empty, 34);
            card.BorderBrush = Theme.Line;
            Add(card);
            return;
        }

        var list = new StackPanel();
        for (int i = 0; i < skills.Count; i++)
        {
            if (i > 0) list.Children.Add(Ui.Divider(2));
            list.Children.Add(SkillRow(skills[i]));
        }
        Add(Ui.Card(list, 8));
    }

    // ---------------- Bridge card ----------------

    void BuildBridgeCard()
    {
        var st = SyncService.GetBridgeStatus();
        bool on = Settings.Current.BridgeEnabled;

        string statusText;
        string statusHex;
        if (!on) { statusText = Loc.T("Bridge is off: skills are not offered to Claude.", "Köprü kapalı: skill'ler Claude'a sunulmuyor."); statusHex = Theme.MutedHex; }
        else if (st.Total == 0) { statusText = Loc.T("No profiles yet. The bridge connects automatically when a profile is added.", "Henüz profil yok. Profil eklendiğinde köprü otomatik bağlanır."); statusHex = Theme.MutedHex; }
        else if (st.Connected == st.Total) { statusText = Loc.T("Bridge connected to all ", "Köprü ") + st.Total + Loc.T(" profile(s).", " profilin hepsine bağlı."); statusHex = Theme.OkHex; }
        else { statusText = Loc.T("Bridge connected to ", "Köprü ") + st.Connected + "/" + st.Total + Loc.T(" profile(s). Use \"Connect to all profiles\" to finish.", " profile bağlı. \"Tüm profillere bağla\" ile tamamla."); statusHex = Theme.OlderHex; }

        var head = Ui.Row(
            new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = Theme.Brush(statusHex), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center },
            Ui.Text(statusText, 14, null, true));

        var explain = Ui.Muted(
            Loc.T("How it works: this app adds a small tool called \"claude-skills\" to each profile's Claude. When a skill fits the task, Claude reads it through this tool and follows it. ", "Nasıl çalışır: bu uygulama her profilin Claude'una \"claude-skills\" adlı küçük bir araç ekler. Claude, görevine uyan bir skill olduğunda bu araçtan skill'i okuyup uygular. ") +
            Loc.T("Skills do not show up in Claude's own \"Customize > Skills\" list, but they work the same in every account. The connection takes effect when Claude windows are reopened.", "Skill'ler Claude'un kendi \"Customize > Skills\" listesinde görünmez; ama her hesapta aynı şekilde çalışır. Bağlantı, Claude pencereleri yeniden açıldığında devreye girer."));
        explain.Margin = new Thickness(0, 8, 0, 14);

        var bridgeBtns = Ui.Row(
            Ui.Btn(Loc.T("Connect to all profiles", "Tüm profillere bağla"), ApplyBridge, Theme.GLink, "BtnPrimary"),
            Ui.Btn(Loc.T("Remove connection", "Bağlantıyı kaldır"), RemoveBridge, Theme.GCancel));
        ((FrameworkElement)bridgeBtns.Children[0]).Margin = new Thickness(0, 0, 10, 0);

        var mainToggle = Ui.Toggle(Settings.Current.BridgeInMain, v =>
        {
            Settings.Current.BridgeInMain = v;
            Settings.Save();
            var main = ClaudeLocator.FindMainDataDir();
            if (main == null) { SetMessage(Loc.T("Main Claude's data folder was not found.", "Ana Claude'un veri klasörü bulunamadı."), true); return; }
            var err = v ? McpConfig.EnsureBridge(McpConfig.ConfigOf(main)) : McpConfig.RemoveBridge(McpConfig.ConfigOf(main));
            SetMessage(err == null ? (v ? Loc.T("Also connected to main Claude. Restart main Claude.", "Ana Claude'a da bağlandı. Ana Claude'u yeniden başlat.") : Loc.T("Removed from main Claude.", "Ana Claude'dan kaldırıldı.")) : Loc.T("Error: ", "Hata: ") + err, err != null);
        });
        var mainRow = Ui.SettingRow(Loc.T("Also connect to main Claude", "Ana Claude'a da bağla"), Loc.T("Use it in the main Claude app as well, in addition to the profiles.", "Profillere ek olarak ana Claude uygulamasında da kullan."), mainToggle);
        mainRow.Margin = new Thickness(0, 16, 0, 0);

        var col = Ui.Col(head, explain, bridgeBtns, Ui.Divider(14), mainRow);
        Add(Ui.Card(col));
    }

    void SetMessage(string text, bool error)
    {
        _message = text;
        _messageIsError = error;
        Refresh();
    }

    async void ApplyBridge()
    {
        Settings.Current.BridgeEnabled = true;
        Settings.Save();
        var errors = await Task.Run(() => SyncService.ApplyBridgeToAll(null));
        if (errors.Count == 0)
            SetMessage(Loc.T("Bridge added to all profiles. Close open Claude windows and reopen them.", "Köprü tüm profillere eklendi. Açık Claude pencerelerini kapatıp yeniden aç."), false);
        else
            SetMessage(Loc.T("Could not add to some profiles: ", "Bazı profillere eklenemedi: ") + string.Join("; ", errors), true);
    }

    async void RemoveBridge()
    {
        if (!Dialogs.Confirm(Window.GetWindow(this), Loc.T("Remove connection", "Bağlantıyı kaldır"),
            Loc.T("The bridge will be removed from all profiles (and main Claude). Your skills are not deleted; you can reconnect at any time.", "Köprü tüm profillerden (ve ana Claude'dan) kaldırılacak. Skill'lerin silinmez, istediğin zaman tekrar bağlayabilirsin."), Loc.T("Remove", "Kaldır"), false)) return;
        Settings.Current.BridgeEnabled = false;
        Settings.Save();
        var errors = await Task.Run(() => SyncService.RemoveBridgeFromAll());
        SetMessage(errors.Count == 0 ? Loc.T("Bridge removed.", "Köprü kaldırıldı.") : Loc.T("Some could not be removed: ", "Bazıları kaldırılamadı: ") + string.Join("; ", errors), errors.Count > 0);
    }

    // ---------------- Toolbar ----------------

    void BuildToolbar()
    {
        var row = new WrapPanel { Orientation = Orientation.Horizontal };
        Action<Button> m = b => b.Margin = new Thickness(0, 0, 10, 8);
        var zip = Ui.Btn(Loc.T("Add zip", "Zip ekle"), PickZips, Theme.GAdd, "BtnPrimary");
        var folder = Ui.Btn(Loc.T("Add folder", "Klasör ekle"), PickFolder, Theme.GFolder);
        var open = Ui.Btn(Loc.T("Open library folder", "Kütüphane klasörünü aç"), OpenLibraryFolder, Theme.GOpenWindow);
        var scan = Ui.Btn(Loc.T("Scan main Claude", "Ana Claude'dan tara"), ScanMain, Theme.GSearch);
        m(zip); m(folder); m(open); m(scan);
        row.Children.Add(zip);
        row.Children.Add(folder);
        row.Children.Add(open);
        row.Children.Add(scan);
        Add(row, 6);
    }

    void PickZips()
    {
        var dlg = new OpenFileDialog { Filter = Loc.T("Skill zip (*.zip)|*.zip|All files (*.*)|*.*", "Skill zip (*.zip)|*.zip|Tüm dosyalar (*.*)|*.*"), Multiselect = true, Title = Loc.T("Select a skill zip", "Skill zip dosyası seç") };
        if (dlg.ShowDialog() == true) HandleDrop(dlg.FileNames);
    }

    void PickFolder()
    {
        var dlg = new OpenFolderDialog { Title = Loc.T("Select a folder that contains SKILL.md", "SKILL.md içeren klasörü seç") };
        if (dlg.ShowDialog() == true) HandleDrop(new[] { dlg.FolderName });
    }

    void OpenLibraryFolder()
    {
        try
        {
            SkillLibrary.EnsureDir();
            Process.Start(new ProcessStartInfo(SkillLibrary.Dir) { UseShellExecute = true });
        }
        catch (Exception e) { SetMessage("Could not open folder: " + e.Message, true); }
    }

    /// <summary>Adds zip files and folders to the library (used by drag-and-drop, the file picker and the main window).</summary>
    public void HandleDrop(string[] paths)
    {
        var added = new List<string>();
        var errors = new List<string>();
        foreach (var p in paths)
        {
            string err;
            if (Directory.Exists(p)) err = SkillLibrary.AddFolder(p, added);
            else if (p.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) err = SkillLibrary.AddZip(p, added);
            else err = Loc.T("Unsupported file (must be a zip or a folder): ", "Desteklenmeyen dosya (zip ya da klasör olmalı): ") + Path.GetFileName(p);
            if (err != null) errors.Add(err);
        }
        if (errors.Count > 0) SetMessage((added.Count > 0 ? added.Count + Loc.T(" skill(s) added; ", " skill eklendi; ") : "") + string.Join(" ", errors), true);
        else SetMessage(added.Count + Loc.T(" skill(s) added: ", " skill eklendi: ") + string.Join(", ", added) + Loc.T(". You may need to reopen Claude windows for Claude to notice the new skill.", ". Claude'un yeni skill'i fark etmesi için açık pencereleri yeniden açman gerekebilir."), false);
    }

    void ScanMain()
    {
        var owner = Window.GetWindow(this);
        var found = SkillLibrary.ScanMainForSkills();
        if (found.Count == 0)
        {
            Dialogs.Info(owner, Loc.T("No skills found in main Claude", "Ana Claude'da skill bulunamadı"),
                Loc.T("No SKILL.md was found in main Claude's local folders. Skills uploaded through \"Customize > Skills\" are usually stored against your account and not written to disk.\n\n", "Ana Claude'un yerel klasörlerinde SKILL.md bulunamadı. \"Customize > Skills\" ile yüklenen skill'ler çoğunlukla hesabına bağlı olarak saklanır ve diske yazılmaz.\n\n") +
                Loc.T("Solution: drag the skill's zip file here.", "Çözüm: skill'in zip dosyasını buraya sürükleyip bırak."));
            return;
        }
        var names = string.Join(", ", found.Select(f => Path.GetFileName(f)));
        if (!Dialogs.Confirm(owner, found.Count + Loc.T(" skill(s) found", " skill bulundu"), names + Loc.T("\n\nAdd them all to the library? (Skills with the same name are left alone.)", "\n\nHepsi kütüphaneye alınsın mı? (Aynı adlı olanlara dokunulmaz.)"), Loc.T("Import", "İçe aktar"), false)) return;
        var added = new List<string>();
        var err = SkillLibrary.ImportFoundFolders(found, added);
        SetMessage(err == null ? added.Count + Loc.T(" skill(s) imported.", " skill içe alındı.") : Loc.T("Error: ", "Hata: ") + err, err != null);
    }

    // ---------------- Skill row ----------------

    UIElement SkillRow(SkillInfo s)
    {
        var g = new Grid { Margin = new Thickness(10, 10, 10, 10) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var tog = Ui.Toggle(s.Enabled, v => { SkillLibrary.SetEnabled(s.Id, v); });
        tog.ToolTip = Loc.T("Claude does not see this skill while it is off", "Kapalıyken Claude bu skill'i görmez");
        tog.Margin = new Thickness(0, 0, 16, 0);
        Grid.SetColumn(tog, 0);
        g.Children.Add(tog);

        var mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        mid.Children.Add(Ui.Text(s.Id, 14.5, null, true));
        var desc = Ui.Muted(string.IsNullOrWhiteSpace(s.Description) ? Loc.T("(no description)", "(açıklama yok)") : s.Description, 12.5);
        desc.MaxHeight = 36;
        desc.TextTrimming = TextTrimming.CharacterEllipsis;
        desc.Margin = new Thickness(0, 2, 0, 0);
        mid.Children.Add(desc);
        Grid.SetColumn(mid, 1);
        g.Children.Add(mid);

        var chip = ScopeChip.Create(
            () => Scope.SkillSelection(s.Id),
            sel => Scope.SetSkill(s.Id, sel, ProfileManager.Numbers()),
            () => SetMessage(Loc.T("Selection saved. It applies the next time Claude uses the skill tool.", "Seçim kaydedildi. Claude skill aracını bir sonraki kullanışında geçerli olur."), false));
        if (chip != null)
        {
            ((FrameworkElement)chip).Margin = new Thickness(12, 0, 0, 0);
            Grid.SetColumn(chip, 2);
            g.Children.Add(chip);
        }

        var size = Ui.Muted(s.FileCount + Loc.T(" file(s) · ", " dosya · ") + SkillLibrary.FormatSize(s.Bytes), 12, false);
        size.Margin = new Thickness(14, 0, 10, 0);
        size.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(size, 3);
        g.Children.Add(size);

        var del = Ui.IconBtn(Theme.GDelete, Loc.T("Delete skill", "Skill'i sil"), () => DeleteSkill(s));
        Grid.SetColumn(del, 4);
        g.Children.Add(del);
        return g;
    }

    void DeleteSkill(SkillInfo s)
    {
        if (!Dialogs.Confirm(Window.GetWindow(this), Loc.T("Delete skill", "Skill'i sil"), "\"" + s.Id + Loc.T("\" will be deleted from the library and disappear from all accounts.", "\" kütüphaneden silinecek. Tüm hesaplardan kalkar."), Loc.T("Delete", "Sil"), true)) return;
        SkillLibrary.Remove(s.Id);
        SetMessage("\"" + s.Id + Loc.T("\" deleted.", "\" silindi."), false);
    }
}
