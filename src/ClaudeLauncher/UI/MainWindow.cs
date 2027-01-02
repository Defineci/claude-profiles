using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Interop;
using System.Windows.Media;
using ClaudeLauncher.Core;
using ClaudeLauncher.UI.Pages;

namespace ClaudeLauncher.UI;

/// <summary>App panel: Profiles, Skills, Sync, Settings, Diagnostics.</summary>
public class MainWindow : Window
{
    readonly ContentControl _host = new ContentControl();
    readonly Dictionary<string, PageBase> _pages = new Dictionary<string, PageBase>();
    readonly Dictionary<string, RadioButton> _nav = new Dictionary<string, RadioButton>();
    string _current;

    static readonly string[][] NavItems =
    {
        new[] { "profiles", Loc.T("Profiles", "Profiller"), Theme.GProfiles },
        new[] { "skills", Loc.T("Skill library", "Skill kütüphanesi"), Theme.GLibrary },
        new[] { "mcp", Loc.T("MCP servers", "MCP sunucuları"), Theme.GLink },
        new[] { "sync", Loc.T("Sync", "Senkron"), Theme.GSync },
        new[] { "settings", Loc.T("Settings", "Ayarlar"), Theme.GSettings },
        new[] { "diag", Loc.T("Diagnostics", "Tanı"), Theme.GInfo },
    };

    public MainWindow()
    {
        Title = AppPaths.AppName;
        Width = 1040;
        Height = 700;
        MinWidth = 820;
        MinHeight = 560;
        Background = Theme.Bg;
        Foreground = Theme.Text;
        FontFamily = Theme.UiFont;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        UseLayoutRounding = true;
        var ico = Icons.App;
        if (ico != null) Icon = ico;
        AllowDrop = true;

        SourceInitialized += (s, e) => NativeMethods.UseDarkTitleBar(new WindowInteropHelper(this).Handle);
        Closing += OnClosing;
        PreviewDragOver += (s, e) =>
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        Drop += OnDrop;

        var root = new Grid();
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var side = BuildSidebar();
        Grid.SetColumn(side, 0);
        root.Children.Add(side);
        // The page area sits on a soft accent glow that fades out from the top-left corner.
        var stage = new Border { Background = Theme.Glow, Child = _host };
        Grid.SetColumn(stage, 1);
        root.Children.Add(stage);
        Content = root;

        Navigate("profiles");
    }

    UIElement BuildSidebar()
    {
        var border = new Border
        {
            Background = Theme.Sidebar,
            BorderBrush = Theme.Line,
            BorderThickness = new Thickness(0, 0, 1, 0)
        };
        var dock = new DockPanel { Margin = new Thickness(14, 22, 14, 16) };

        // Top: logo + name
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 0, 24) };
        var app = Icons.App;
        if (app != null)
        {
            var logoImg = new Image { Source = app, Width = 26, Height = 26 };
            RenderOptions.SetBitmapScalingMode(logoImg, BitmapScalingMode.HighQuality);
            head.Children.Add(new Border
            {
                Width = 42,
                Height = 42,
                CornerRadius = new CornerRadius(13),
                Background = Theme.Tint(Theme.AccentHex, "22"),
                BorderBrush = Theme.Tint(Theme.AccentHex, "44"),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 12, 0),
                Child = logoImg
            });
        }
        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(Ui.Text("Claude", 16, null, true));
        names.Children.Add(Ui.Text(Loc.T("Profiles", "Profilleri"), 12, Theme.Muted));
        head.Children.Add(names);
        DockPanel.SetDock(head, Dock.Top);
        dock.Children.Add(head);

        // Bottom: version
        var ver = Ui.Pill("v" + AppPaths.Version, Theme.MutedHex);
        ver.HorizontalAlignment = HorizontalAlignment.Left;
        ver.Margin = new Thickness(6, 10, 0, 0);
        DockPanel.SetDock(ver, Dock.Bottom);
        dock.Children.Add(ver);

        // Middle: navigation
        var nav = new StackPanel();
        foreach (var it in NavItems)
        {
            var key = it[0];
            var rb = new RadioButton { Style = Theme.Style("NavItem"), GroupName = "nav" };
            var icon = Ui.Icon(it[2], 16);
            icon.ClearValue(TextBlock.ForegroundProperty);
            icon.Width = 28;
            var label = new TextBlock { Text = it[1], FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center };
            rb.Content = Ui.Row(icon, label);
            rb.Checked += (s, e) => ShowPage(key);
            _nav[key] = rb;
            nav.Children.Add(rb);
        }
        dock.Children.Add(nav);

        border.Child = dock;
        return border;
    }

    PageBase GetPage(string key)
    {
        PageBase p;
        if (_pages.TryGetValue(key, out p)) return p;
        switch (key)
        {
            case "skills": p = new SkillsPage(); break;
            case "mcp": p = new McpPage(); break;
            case "sync": p = new SyncPage(); break;
            case "settings": p = new SettingsPage(); break;
            case "diag": p = new DiagnosticsPage(); break;
            default: p = new ProfilesPage(); break;
        }
        _pages[key] = p;
        return p;
    }

    void ShowPage(string key)
    {
        _current = key;
        var p = GetPage(key);
        _host.Content = p;
        p.OnShown();
        Transition();
    }

    /// <summary>A short fade-and-rise when a page appears.</summary>
    void Transition()
    {
        try
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            _host.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
            var shift = new TranslateTransform(0, 12);
            _host.RenderTransform = shift;
            shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(240)) { EasingFunction = ease });
        }
        catch (Exception e) { Log.Write("Page transition error: " + e.Message); }
    }

    /// <summary>Switches to another page (the selection in the left menu is updated too).</summary>
    public void Navigate(string key)
    {
        RadioButton rb;
        if (!_nav.TryGetValue(key, out rb)) key = "profiles";
        if (_nav.TryGetValue(key, out rb))
        {
            if (rb.IsChecked == true) ShowPage(key);   // already selected: just refresh
            else rb.IsChecked = true;                  // the Checked event calls ShowPage
        }
    }

    public void RefreshCurrent()
    {
        PageBase p;
        if (_current != null && _pages.TryGetValue(_current, out p)) p.Refresh();
    }

    /// <summary>10-second periodic refresh (only if the page asks for it).</summary>
    public void Tick()
    {
        PageBase p;
        if (_current != null && _pages.TryGetValue(_current, out p)) p.Tick();
    }

    void OnDrop(object sender, DragEventArgs e)
    {
        try
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;
            Navigate("skills");
            var sp = GetPage("skills") as SkillsPage;
            if (sp != null) sp.HandleDrop(files);
            e.Handled = true;
        }
        catch (Exception ex) { Log.Write("Drag-drop error: " + ex.Message); }
    }

    void OnClosing(object sender, CancelEventArgs e)
    {
        if (App.Quitting) return;
        // Closing the window does not quit the app; it keeps running in the tray
        e.Cancel = true;
        Hide();
        if (!Settings.Current.TrayHintShown)
        {
            Settings.Current.TrayHintShown = true;
            Settings.Save();
            App.Instance.Tray.Balloon(AppPaths.AppName, Loc.T("The app keeps running in the taskbar. To quit completely, right-click the tray icon and choose Exit.", "Uygulama görev çubuğunda çalışmaya devam ediyor. Tamamen kapatmak için simgeye sağ tıklayıp Çıkış'ı seç."));
        }
    }
}
