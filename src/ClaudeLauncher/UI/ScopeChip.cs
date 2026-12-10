using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ClaudeLauncher.Core;

namespace ClaudeLauncher.UI;

/// <summary>
/// The small "All profiles ▾" chip shown on an MCP server or skill row. It only exists while the setting
/// "Choose MCP servers and skills per profile" is on; clicking it opens a checklist of the profiles.
/// </summary>
public static class ScopeChip
{
    /// <summary>
    /// Returns null while the per-profile switch is off (so rows look exactly as before).
    /// get: the stored selection (null = all). set: stores the new selection (null = all). changed: runs after the menu closes with a different selection.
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

        var toggle = new MenuToggle();
        toggle.Attach(chip);

        chip.MouseEnter += (s, e) => chip.Background = Theme.CardHover;
        chip.MouseLeave += (s, e) => chip.Background = Theme.Field;
        chip.MouseLeftButtonUp += (s, e) =>
        {
            e.Handled = true;
            if (toggle.ShouldSkip()) return;   // second press on the open menu: just close it
            Open(chip, get, set, changed, refreshLabel, toggle);
        };
        return chip;
    }

    static void Open(FrameworkElement target, Func<List<int>> get, Action<List<int>> set, Action changed, Action refreshLabel, MenuToggle toggle)
    {
        var profiles = ProfileManager.Cached();
        var existing = profiles.Select(p => p.N).ToList();

        var cm = new ContextMenu { Style = Theme.Style("CtxMenu"), PlacementTarget = target, Placement = PlacementMode.Bottom };
        toggle.Track(cm);

        if (profiles.Count == 0)
        {
            var none = new MenuItem { Header = Loc.T("No profiles yet", "Henüz profil yok"), Style = Theme.Style("CtxItemNormal"), IsEnabled = false };
            cm.Items.Add(none);
            cm.IsOpen = true;
            return;
        }

        // Working copy of the selection: null means "all".
        var start = get();
        var sel = start == null ? new HashSet<int>(existing) : new HashSet<int>(start);
        bool dirty = false;

        var allItem = new MenuItem { Style = Theme.Style("CtxItemNormal"), StaysOpenOnClick = true };
        var items = new List<KeyValuePair<int, MenuItem>>();

        Action update = () =>
        {
            allItem.Header = (existing.All(sel.Contains) ? "✓   " : "      ") + Loc.T("All profiles", "Tüm profiller");
            foreach (var kv in items)
                kv.Value.Header = (sel.Contains(kv.Key) ? "✓   " : "      ") + Name(profiles, kv.Key);
        };

        allItem.Click += (s, e) =>
        {
            foreach (var n in existing) sel.Add(n);
            dirty = true;
            update();
        };
        cm.Items.Add(allItem);
        cm.Items.Add(new Border { Height = 1, Margin = new Thickness(6, 4, 6, 4), Background = Theme.Brush("#33FFFFFF") });

        foreach (var p in profiles)
        {
            int n = p.N;
            var it = new MenuItem { Style = Theme.Style("CtxItemNormal"), StaysOpenOnClick = true };
            it.Click += (s, e) =>
            {
                if (!sel.Remove(n)) sel.Add(n);
                dirty = true;
                update();
            };
            items.Add(new KeyValuePair<int, MenuItem>(n, it));
            cm.Items.Add(it);
        }
        update();

        cm.Closed += (s, e) =>
        {
            if (!dirty) return;
            var all = existing.All(sel.Contains);
            set(all ? null : sel.OrderBy(x => x).ToList());
            refreshLabel();
            if (changed != null) changed();
        };
        cm.IsOpen = true;
    }

    static string Name(List<ProfileInfo> profiles, int n)
    {
        var p = profiles.FirstOrDefault(x => x.N == n);
        return p == null ? "Claude " + n : p.Display;
    }
}
