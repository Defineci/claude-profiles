using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClaudeLauncher.Core;

namespace ClaudeLauncher.UI;

/// <summary>
/// The small "All profiles ▾" chip shown on an MCP server or skill row. It only exists while the setting
/// "Choose MCP servers and skills per profile" is on; pressing it opens a checklist of the profiles, pressing it again closes the list.
/// </summary>
public static class ScopeChip
{
    /// <summary>
    /// Returns null while the per-profile switch is off (so rows look exactly as before).
    /// get: the stored selection (null = all). set: stores the new selection (null = all). changed: runs after the list closes with a different selection.
    /// </summary>
    public static UIElement Create(Func<List<int>> get, Action<List<int>> set, Action changed)
    {
        if (!Scope.Enabled) return null;

        var label = Ui.Text("", 12, Theme.Text, false, false);
        var chevron = Ui.Icon("", 10, Theme.Muted);
        chevron.Margin = new Thickness(8, 1, 0, 0);
        var inner = new StackPanel { Orientation = Orientation.Horizontal };
        inner.Children.Add(label);
        inner.Children.Add(chevron);

        var chip = new Border
        {
            Background = Theme.Field,
            BorderBrush = Theme.Line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(11, 5, 11, 5),
            Cursor = Cursors.Hand,
            Child = inner,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = Loc.T("Choose which profiles get this", "Hangi profillerde kullanılacağını seç")
        };

        Action refreshLabel = () => { label.Text = Scope.Describe(get()); };
        refreshLabel();

        var menu = new DropMenu(chip);
        bool pressed = false;
        chip.MouseEnter += (s, e) => chip.Background = Theme.CardHover;
        chip.MouseLeave += (s, e) => chip.Background = Theme.Field;
        chip.MouseLeftButtonDown += (s, e) => { pressed = true; };
        chip.MouseLeftButtonUp += (s, e) =>
        {
            e.Handled = true;
            if (!pressed) return;
            pressed = false;
            if (menu.IsOpen) { menu.Close(); return; }   // pressed again while open: close
            Open(menu, get, set, changed, refreshLabel);
        };
        return chip;
    }

    static void Open(DropMenu menu, Func<List<int>> get, Action<List<int>> set, Action changed, Action refreshLabel)
    {
        var profiles = ProfileManager.Cached();
        var existing = profiles.Select(p => p.N).ToList();

        // Working copy of the selection: null means "all".
        var start = get();
        var sel = start == null ? new HashSet<int>(existing) : new HashSet<int>(start);
        bool dirty = false;

        Func<List<DropItem>> build = () =>
        {
            var items = new List<DropItem>();
            if (profiles.Count == 0)
            {
                items.Add(new DropItem { Text = Loc.T("No profiles yet", "Henüz profil yok") });
                return items;
            }
            items.Add(new DropItem
            {
                Text = Loc.T("All profiles", "Tüm profiller"),
                Checked = existing.All(sel.Contains),
                KeepOpen = true,
                Click = () => { foreach (var n in existing) sel.Add(n); dirty = true; }
            });
            items.Add(new DropItem { Separator = true });
            foreach (var p in profiles)
            {
                int n = p.N;
                items.Add(new DropItem
                {
                    Text = p.Display,
                    Checked = sel.Contains(n),
                    KeepOpen = true,
                    Click = () => { if (!sel.Remove(n)) sel.Add(n); dirty = true; }
                });
            }
            return items;
        };

        menu.Toggle(build, () =>
        {
            if (!dirty) return;
            var all = existing.All(sel.Contains);
            set(all ? null : sel.OrderBy(x => x).ToList());
            refreshLabel();
            if (changed != null) changed();
        });
    }
}
