using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClaudeLauncher.Core;

namespace ClaudeLauncher.UI;

/// <summary>Menu opened by right-clicking the tray icon: same slide-open animation, with "Open" and "Exit" at the bottom.</summary>
public class TrayMenu : FlyoutWindow
{
    protected override void BuildContent()
    {
        var col = new StackPanel { Width = 244 };

        col.Children.Add(Item(Theme.GAdd, Loc.T("Add account", "Yeni hesap ekle"), () => App.Instance.AddProfile()));
        col.Children.Add(Item(Theme.GLibrary, Loc.T("Skill library", "Skill kütüphanesi"), () => App.Instance.OpenMain("skills")));
        col.Children.Add(Item(Theme.GSync, Loc.T("Sync settings", "Ayarları senkronla"), () => App.Instance.RunSync()));
        col.Children.Add(Item(Theme.GStop, Loc.T("Close all profiles", "Tüm profilleri kapat"), () => App.Instance.StopAllProfiles()));
        col.Children.Add(Separator());
        col.Children.Add(CheckItem(Loc.T("Start with Windows", "Windows ile başlat"), StartupManager.IsEnabled()));
        col.Children.Add(Separator());

        var btns = new Grid { Margin = new Thickness(2, 4, 2, 2) };
        btns.ColumnDefinitions.Add(new ColumnDefinition());
        btns.ColumnDefinitions.Add(new ColumnDefinition());
        var open = Ui.Btn(Loc.T("Open", "Aç"), () => HideAnimated(() => App.Instance.OpenMain()), Theme.GOpenWindow, "BtnPrimary");
        open.Margin = new Thickness(0, 0, 4, 0);
        var exit = Ui.Btn(Loc.T("Exit", "Çıkış"), () => HideAnimated(() => App.Instance.Quit()), Theme.GPower);
        exit.Margin = new Thickness(4, 0, 0, 0);
        Grid.SetColumn(open, 0);
        Grid.SetColumn(exit, 1);
        btns.Children.Add(open);
        btns.Children.Add(exit);
        col.Children.Add(btns);

        Shell.Child = col;
    }

    static Border Separator()
    {
        return new Border { Height = 1, Margin = new Thickness(8, 6, 8, 6), Background = Theme.Brush("#1FFFFFFF") };
    }

    Border Row(UIElement content, Action click)
    {
        var b = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 9, 10, 9),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = content
        };
        b.MouseEnter += (s, e) => b.Background = Theme.Hover;
        b.MouseLeave += (s, e) => b.Background = Brushes.Transparent;
        b.MouseLeftButtonUp += (s, e) => click();
        return b;
    }

    Border Item(string glyph, string text, Action action)
    {
        var icon = Ui.Icon(glyph, 15);
        icon.Width = 26;
        var row = Ui.Row(icon, Ui.Text(text, 13.5));
        return Row(row, () => HideAnimated(action));
    }

    /// <summary>Option that toggles without closing the menu (the check mark is updated in place).</summary>
    Border CheckItem(string text, bool on)
    {
        var icon = Ui.Icon(Theme.GCheck, 15, Theme.Accent);
        icon.Width = 26;
        icon.Opacity = on ? 1 : 0;
        var row = Ui.Row(icon, Ui.Text(text, 13.5));
        bool state = on;
        Border item = null;
        item = Row(row, () =>
        {
            var err = App.Instance.SetStartup(!state);
            if (err != null) return;
            state = !state;
            icon.Opacity = state ? 1 : 0;
        });
        return item;
    }
}
