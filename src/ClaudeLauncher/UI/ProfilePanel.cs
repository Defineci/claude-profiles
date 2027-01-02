using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClaudeLauncher.Core;

namespace ClaudeLauncher.UI;

/// <summary>Profile panel opened by left-clicking the tray icon: click a tile to open that account.</summary>
public class ProfilePanel : FlyoutWindow
{
    const double TileSize = 64;
    const double TileGap = 3;
    const int MaxCols = 5;

    StackPanel _tiles;

    protected override void BuildContent()
    {
        // Never scan processes here: this runs on the UI thread every time the panel opens or refreshes, and a full
        // scan of all Claude processes (or the PowerShell fallback) can take seconds. The background poll keeps this fresh.
        var snap = ProfileManager.Cached();
        int cols = Math.Max(3, Math.Min(MaxCols, snap.Count));

        _tiles = new StackPanel { Orientation = Orientation.Vertical, Width = cols * (TileSize + 2 * TileGap) };

        // Top row: action tiles
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        actions.Children.Add(MakeTile("+", "#6B7078", false, null, Loc.T("Add account", "Yeni hesap ekle"),
            () => HideAnimated(() => App.Instance.AddProfile()), null));
        actions.Children.Add(MakeTile(Theme.GRefresh, "#3B82F6", true, null, Loc.T("Apply main Claude settings and the skill bridge to all profiles", "Ana Claude ayarlarını ve skill köprüsünü tüm profillere uygula"),
            () => HideAnimated(() => App.Instance.RunSync()), null));
        actions.Children.Add(MakeTile(Theme.GOpenWindow, Theme.AccentHex, true, null, Loc.T("Open the app window", "Uygulama panelini aç"),
            () => HideAnimated(() => App.Instance.OpenMain()), null));
        _tiles.Children.Add(actions);

        if (snap.Count > 0)
        {
            _tiles.Children.Add(new Border { Height = 1, Margin = new Thickness(8, 4, 8, 4), Background = Theme.Brush("#1FFFFFFF") });
            StackPanel row = null;
            int i = 0;
            foreach (var p in snap)
            {
                if (i % cols == 0)
                {
                    row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                    _tiles.Children.Add(row);
                }
                var pp = p;
                row.Children.Add(MakeTile(p.N.ToString(), Theme.ProfileHex(p.N), false, Theme.DotHex(p.Dot), Tip(p),
                    () => { HideAnimated(); App.Instance.StartProfile(pp.N); }, ProfileMenu(p), p.N));
                i++;
            }
        }

        Shell.Child = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            MaxHeight = 420,
            Content = _tiles
        };
    }

    /// <summary>The panel opens at once with the last known state; the fresh process scan runs in the background and updates it if something changed.</summary>
    protected override async void OnShown()
    {
        try
        {
            var before = ProfileManager.LastRunning;
            var now = await Task.Run(() => ProfileManager.Poll());
            if (IsVisible && !IsHiding && !KeepOpen && !now.SetEquals(before)) RefreshContent();
        }
        catch (Exception e) { Log.Write("Panel scan error: " + e.Message); }
    }

    static string Tip(ProfileInfo p)
    {
        var tip = p.Display;
        if (p.Running) tip += Loc.T("  (open)", "  (açık)");
        else if (p.LastClosed.HasValue) tip += Loc.T("\nLast closed: ", "\nSon kapanış: ") + p.LastClosed.Value.ToString("dd.MM HH:mm");
        return tip + Loc.T("\nRight-click: end task / remove", "\nSağ tık: sonlandır / kaldır");
    }

    Border MakeTile(string badge, string badgeHex, bool glyph, string dotHex, string tip, Action click, ContextMenu menu, int profileN = 0)
    {
        var tile = new Border
        {
            Width = TileSize,
            Height = TileSize,
            Margin = new Thickness(TileGap),
            CornerRadius = new CornerRadius(14),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            ToolTip = tip
        };
        tile.MouseEnter += (s, e) => tile.Background = Theme.Hover;
        tile.MouseLeave += (s, e) => tile.Background = Brushes.Transparent;
        tile.MouseLeftButtonUp += (s, e) => click();

        // The icon is dead center; the badge overlaps it, overflowing the bottom-right corner
        var grid = new Grid { Width = 44, Height = 44, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var src = Icons.Claude;
        var custom = profileN > 0 ? Avatar.Load(ImageStore.Profile, profileN.ToString()) : null;
        if (custom != null)
        {
            grid.Children.Add(new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(12), Background = new ImageBrush(custom) { Stretch = Stretch.UniformToFill } });
        }
        else if (src != null)
        {
            var img = new Image { Source = src, Width = 44, Height = 44 };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            grid.Children.Add(img);
        }
        else
        {
            grid.Children.Add(new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(10), Background = Theme.Accent });
        }

        var bd = new Border
        {
            Width = 22,
            Height = 22,
            CornerRadius = new CornerRadius(11),
            Background = Theme.Brush(badgeHex),
            BorderBrush = Theme.Brush("#1E1F23"),
            BorderThickness = new Thickness(2),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, -7, -7)
        };
        var tb = new TextBlock
        {
            Text = badge,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (glyph) { tb.FontFamily = Theme.IconFont; tb.FontSize = 11; }
        else
        {
            tb.FontWeight = FontWeights.Bold;
            tb.FontSize = badge.Length >= 2 ? 10 : (badge == "+" ? 15 : 12);
        }
        bd.Child = tb;
        grid.Children.Add(bd);

        if (dotHex != null)
        {
            grid.Children.Add(new Border
            {
                Width = 12,
                Height = 12,
                CornerRadius = new CornerRadius(6),
                Background = Theme.Brush(dotHex),
                BorderBrush = Theme.Brush("#1E1F23"),
                BorderThickness = new Thickness(2),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -4, -4, 0)
            });
        }

        tile.Child = grid;
        if (menu != null) tile.ContextMenu = menu;
        return tile;
    }

    // ---------------- Profile tile right-click menu ----------------

    ContextMenu ProfileMenu(ProfileInfo p)
    {
        var cm = new ContextMenu { Style = Theme.Style("CtxMenu") };
        if (p.Running)
        {
            var stop = new MenuItem { Header = Loc.T("End task", "Görevi sonlandır"), Style = Theme.Style("CtxItemNormal") };
            stop.Click += (s, e) => StopProfile(p.N);
            cm.Items.Add(stop);
        }
        var del = new MenuItem { Header = Loc.T("Remove profile", "Profili kaldır"), Style = Theme.Style("CtxItemDanger") };
        del.Click += (s, e) => RemoveProfile(p);
        cm.Items.Add(del);
        cm.Opened += (s, e) => { KeepOpen = true; };
        cm.Closed += (s, e) => { KeepOpen = false; HideIfInactive(); };
        return cm;
    }

    /// <summary>Closes the panel if the window is not active after the menu closes.</summary>
    void HideIfInactive()
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        t.Tick += (s, e) =>
        {
            t.Stop();
            if (IsVisible && !KeepOpen && !IsActive) HideAnimated();
        };
        t.Start();
    }

    async void StopProfile(int n)
    {
        KeepOpen = true;
        try { await Task.Run(() => ProfileManager.Stop(n)); }
        catch (Exception e) { Log.Write("Profile end error: " + e.Message); }
        finally { KeepOpen = false; }
        RefreshContent();
    }

    async void RemoveProfile(ProfileInfo p)
    {
        KeepOpen = true;
        try
        {
            var msg = p.Display + Loc.T(" profile will be deleted.\nThe sign-in, settings and local data in this profile are permanently lost. Main Claude is not affected.", " profili silinecek.\nBu profildeki oturum, ayar ve yerel veriler kalıcı olarak kaybolur. Ana Claude etkilenmez.");
            if (p.Running) msg += Loc.T("\n\nThis profile is currently open and will be closed first.", "\n\nBu profil şu an açık, önce kapatılacak.");
            if (!Dialogs.Confirm(this, Loc.T("Remove profile", "Profili kaldır"), msg, Loc.T("Remove", "Kaldır"), true)) return;
            var err = await Task.Run(() => ProfileManager.Remove(p.N));
            if (err == null)
            {
                Avatar.Remove(ImageStore.Profile, p.N.ToString());
                ProfileColors.Set(p.N, null);
            }
            if (err != null) Dialogs.Info(this, Loc.T("Could not delete the profile", "Profil silinemedi"), err);
        }
        catch (Exception e) { Log.Write("Profile delete error: " + e.Message); }
        finally { KeepOpen = false; }
        RefreshContent();
        if (IsVisible) Activate();
    }
}
