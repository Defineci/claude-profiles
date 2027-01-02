using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using ClaudeLauncher.Core;

namespace ClaudeLauncher.UI.Pages;

public class ProfilesPage : PageBase
{
    bool _busy;

    public ProfilesPage() : base(Loc.T("Profiles", "Profiller"), Loc.T("Each account runs in its own window, independent of the others. Click a card to open the account.", "Her hesap kendi penceresinde, birbirinden bağımsız çalışır. Karta tıkla, hesap açılsın.")) { }

    public override void Tick()
    {
        if (!_busy && !DropMenu.AnyOpen) Refresh();   // do not rebuild the page under an open drop-down
    }

    protected override void Build()
    {
        var list = ProfileManager.Cached();
        int open = list.Count(p => p.Running);

        var update = UpdateUi.Banner();
        if (update != null) Add(update);

        // Warning when Claude was not found
        if (ClaudeLocator.FindExe() == null)
        {
            var warn = Ui.Row(
                Ui.Icon(Theme.GInfo, 18, Theme.Brush(Theme.OlderHex)),
                Ui.Col(
                    Ui.Text(Loc.T("Claude app not found", "Claude uygulaması bulunamadı"), 14, null, true),
                    Ui.Muted(Loc.T("If the Claude desktop app isn't installed, install it first. If it is, you can pick claude.exe manually on the Settings page.", "Claude masaüstü uygulaması kurulu değilse önce onu kur. Kuruluysa Ayarlar sayfasından Claude.exe dosyasını elle seçebilirsin."))));
            ((FrameworkElement)warn.Children[0]).Margin = new Thickness(0, 0, 12, 0);
            ((FrameworkElement)warn.Children[1]).MaxWidth = 700;
            var card = Ui.Card(warn);
            card.BorderBrush = Theme.Brush(Theme.OlderHex);
            Add(card);
        }

        // Toolbar
        var bar = new DockPanel();
        var right = Ui.Muted(list.Count + Loc.T(" profile(s) · ", " profil · ") + open + Loc.T(" open", " açık"), 13, false);
        right.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(right, Dock.Right);
        bar.Children.Add(right);
        var add = Ui.Btn(Loc.T("Add account", "Yeni hesap ekle"), () => App.Instance.AddProfile(), Theme.GAdd, "BtnPrimary");
        add.Margin = new Thickness(0, 0, 10, 0);
        var closeAll = Ui.Btn(Loc.T("Close all", "Tümünü kapat"), () => App.Instance.StopAllProfiles(), Theme.GStop);
        closeAll.IsEnabled = open > 0;
        var left = Ui.Row(add, closeAll);
        bar.Children.Add(left);
        Add(bar, 18);

        if (list.Count == 0)
        {
            Add(Ui.Empty(Theme.GProfiles, Loc.T("No profiles yet", "Henüz profil yok"),
                Loc.T("Use \"Add account\" to create the first profile. Claude opens in a new window and you sign in to your account there. Settings and the skill bridge from main Claude are applied automatically.", "\"Yeni hesap ekle\" ile ilk profili oluştur. Claude yeni bir pencerede açılır; oradan hesabına giriş yaparsın. Ana Claude'daki ayarlar ve skill köprüsü otomatik uygulanır.")));
            return;
        }

        var wrap = new FlowGrid { MinItemWidth = 310, Gap = 14 };
        foreach (var p in list) wrap.Children.Add(ProfileCard(p));
        Add(wrap);
    }

    UIElement ProfileCard(ProfileInfo p)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // Left: picture (or the Claude logo) inside a ring of the profile's color. The ring's corners are concentric with the
        // picture's (tile radius 15 + padding 4 + border 2 = 21), and nothing sticks out of it, so the card stays balanced.
        var hex = Theme.ProfileHex(p.N);
        var pic = Avatar.Tile(ImageStore.Profile, p.N.ToString(), 54, Theme.GProfiles, hex, () => App.Instance.RefreshUi(), Icons.Claude);
        var ring = new Border
        {
            Width = 66,
            Height = 66,
            CornerRadius = new CornerRadius(21),
            BorderThickness = new Thickness(2),
            BorderBrush = Theme.Brush(hex),
            Padding = new Thickness(4),
            Margin = new Thickness(0, 0, 16, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = pic
        };
        Grid.SetRow(ring, 0);
        Grid.SetColumn(ring, 0);
        g.Children.Add(ring);

        // Right: name (with the profile number as a small label at the far right, mirroring the picture) + status
        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var nameRow = new DockPanel();
        var num = Ui.Pill("#" + p.N, hex);
        num.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(num, Dock.Right);
        nameRow.Children.Add(num);
        nameRow.Children.Add(Ui.Text(p.Display, 16, null, true));
        info.Children.Add(nameRow);
        var status = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        if (p.Running)
        {
            status.Children.Add(Ui.Pill(Loc.T("Open", "Açık"), Theme.OkHex, true));
        }
        else
        {
            var dotHex = Theme.DotHex(p.Dot);
            if (dotHex != null)
                status.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = Theme.Brush(dotHex), Margin = new Thickness(0, 1, 7, 0), VerticalAlignment = VerticalAlignment.Center });
            string st = p.LastClosed.HasValue ? Loc.T("Closed · ", "Kapalı · ") + Ui.Ago(p.LastClosed) : Loc.T("Not opened yet", "Henüz açılmadı");
            status.Children.Add(Ui.Muted(st, 12.5, false));
        }
        info.Children.Add(status);
        Grid.SetRow(info, 0);
        Grid.SetColumn(info, 1);
        g.Children.Add(info);

        // Bottom: buttons. The small icon buttons have 8 px of empty space around their glyph, so the row is pulled 8 px
        // to the right: the last glyph then lines up with the card's right padding, as the first button does on the left.
        var btns = new DockPanel { Margin = new Thickness(0, 18, -8, 0) };
        var del = Ui.IconBtn(Theme.GDelete, Loc.T("Remove profile", "Profili kaldır"), () => Remove(p));
        DockPanel.SetDock(del, Dock.Right);
        btns.Children.Add(del);
        var ren = Ui.IconBtn(Theme.GEdit, Loc.T("Rename", "Adını değiştir"), () => Rename(p));
        DockPanel.SetDock(ren, Dock.Right);
        btns.Children.Add(ren);
        DropMenu colorMenu = null;
        var colorBtn = Ui.IconBtn(Theme.GColor, Loc.T("Choose a color", "Renk seç"), () => colorMenu.Toggle(() => ColorItems(p)));
        colorMenu = new DropMenu(colorBtn);
        DockPanel.SetDock(colorBtn, Dock.Right);
        btns.Children.Add(colorBtn);

        var main = Ui.Btn(p.Running ? Loc.T("Bring to front", "Öne getir") : Loc.T("Open", "Aç"), () => App.Instance.StartProfile(p.N), p.Running ? null : Theme.GPlay, p.Running ? "BtnGhost" : "BtnPrimary");
        var rowBtns = Ui.Row(main);
        if (p.Running)
        {
            var stop = Ui.Btn(Loc.T("Close", "Kapat"), () => Stop(p), Theme.GStop);
            stop.Margin = new Thickness(8, 0, 0, 0);
            rowBtns.Children.Add(stop);
        }
        btns.Children.Add(rowBtns);
        Grid.SetRow(btns, 1);
        Grid.SetColumnSpan(btns, 2);
        g.Children.Add(btns);

        var card = Ui.Card(g, 18, true);
        var picked = ProfileColors.Get(p.N);
        if (picked != null) card.BorderBrush = Theme.Brush(picked);
        return card;
    }

    // ---------------- Color ----------------

    List<DropItem> ColorItems(ProfileInfo p)
    {
        var current = ProfileColors.Get(p.N);
        var items = new List<DropItem>
        {
            new DropItem { Text = Loc.T("Default", "Varsayılan"), Dot = Theme.BadgeColor(p.N), Checked = current == null, Click = () => SetColor(p, null) }
        };
        foreach (var sw in ProfileColors.Palette)
        {
            var hex = sw.Hex;
            items.Add(new DropItem { Text = sw.Name, Dot = hex, Checked = string.Equals(current, hex, StringComparison.OrdinalIgnoreCase), Click = () => SetColor(p, hex) });
        }
        return items;
    }

    void SetColor(ProfileInfo p, string hex)
    {
        ProfileColors.Set(p.N, hex);
        App.Instance.RefreshUi();
    }

    async void Stop(ProfileInfo p)
    {
        _busy = true;
        try { await Task.Run(() => ProfileManager.Stop(p.N)); }
        catch (Exception e) { Log.Write("Profile close error: " + e.Message); }
        finally { _busy = false; }
        App.Instance.RefreshUi();
    }

    void Rename(ProfileInfo p)
    {
        var name = Dialogs.Prompt(Window.GetWindow(this), Loc.T("Rename", "Adı değiştir"), Loc.T("Give this account a name that is easy to tell apart (if left empty it becomes \"Claude ", "Bu hesaba kolay ayırt edebileceğin bir ad ver (boş bırakırsan \"Claude ") + p.N + Loc.T("\").", "\" olur)."), p.CustomName);
        if (name == null) return;
        ProfileManager.SetName(p.N, name);
        App.Instance.RefreshUi();
    }

    async void Remove(ProfileInfo p)
    {
        var owner = Window.GetWindow(this);
        var msg = p.Display + Loc.T(" profile will be deleted.\nThe sign-in, settings and local data in this profile are permanently lost. Main Claude is not affected.", " profili silinecek.\nBu profildeki oturum, ayar ve yerel veriler kalıcı olarak kaybolur. Ana Claude etkilenmez.");
        if (p.Running) msg += Loc.T("\n\nThis profile is currently open and will be closed first.", "\n\nBu profil şu an açık, önce kapatılacak.");
        if (!Dialogs.Confirm(owner, Loc.T("Remove profile", "Profili kaldır"), msg, Loc.T("Remove", "Kaldır"), true)) return;
        _busy = true;
        string err = null;
        try { err = await Task.Run(() => ProfileManager.Remove(p.N)); }
        catch (Exception e) { err = e.Message; }
        finally { _busy = false; }
        if (err == null)
        {
            Avatar.Remove(ImageStore.Profile, p.N.ToString());
            ProfileColors.Set(p.N, null);
        }
        if (err != null) Dialogs.Info(owner, Loc.T("Could not delete the profile", "Profil silinemedi"), err);
        App.Instance.RefreshUi();
    }
}
