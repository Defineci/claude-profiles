using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using ClaudeLauncher.Core;

namespace ClaudeLauncher.UI;

/// <summary>One line of a <see cref="DropMenu"/>.</summary>
public sealed class DropItem
{
    public string Text = "";
    /// <summary>Hex color of a small round swatch shown before the text (optional).</summary>
    public string Dot;
    /// <summary>Shows a check mark in front.</summary>
    public bool Checked;
    /// <summary>A thin line instead of an item.</summary>
    public bool Separator;
    /// <summary>Clicking keeps the list open (for check lists).</summary>
    public bool KeepOpen;
    public Action Click;
}

/// <summary>
/// A drop-down list under a button or chip. Pressing the button opens it; pressing the same button again closes it;
/// a click anywhere else, Esc, or leaving the window also closes it.
/// It does not rely on WPF's own "click outside" handling (which closes the list and then lets the same click open it again):
/// the list stays open until this class closes it, and presses on the anchor are left to the anchor's own click handler.
/// </summary>
public sealed class DropMenu
{
    static int _open;
    /// <summary>True while any drop-down is open (pages use it to avoid rebuilding themselves under the list).</summary>
    public static bool AnyOpen { get { return _open > 0; } }

    readonly FrameworkElement _anchor;
    Popup _popup;
    Border _shell;
    StackPanel _list;
    Window _win;
    Func<List<DropItem>> _build;
    Action _closed;

    public DropMenu(FrameworkElement anchor) { _anchor = anchor; }

    public bool IsOpen { get { return _popup != null && _popup.IsOpen; } }

    /// <summary>Opens the list, or closes it when it is already open. closed runs once when the list closes.</summary>
    public void Toggle(Func<List<DropItem>> build, Action closed = null)
    {
        if (IsOpen) { Close(); return; }
        Open(build, closed);
    }

    void Open(Func<List<DropItem>> build, Action closed)
    {
        _build = build;
        _closed = closed;
        _list = new StackPanel();
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            MaxHeight = 380,
            Content = _list
        };
        _shell = new Border
        {
            Background = Theme.Brush("#FA26272D"),
            BorderBrush = Theme.Brush("#33FFFFFF"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(4),
            MinWidth = Math.Max(120, _anchor.ActualWidth),
            Child = scroll
        };
        // A popup is not part of the window's tree, so it does not inherit the font by itself.
        TextElement.SetFontFamily(_shell, (FontFamily)_anchor.GetValue(TextElement.FontFamilyProperty));
        Render();

        _popup = new Popup
        {
            PlacementTarget = _anchor,
            Placement = PlacementMode.Bottom,
            VerticalOffset = 4,
            StaysOpen = true,            // we close it ourselves (see the class comment)
            AllowsTransparency = true,
            PopupAnimation = PopupAnimation.Fade,
            Child = _shell
        };

        _win = Window.GetWindow(_anchor);
        if (_win != null)
        {
            _win.PreviewMouseDown += OnWindowDown;
            _win.PreviewKeyDown += OnWindowKey;
            _win.Deactivated += OnWindowGone;
            _win.LocationChanged += OnWindowGone;
            _win.SizeChanged += OnWindowResized;
            _win.StateChanged += OnWindowGone;
        }
        _anchor.Unloaded += OnAnchorUnloaded;

        _popup.IsOpen = true;
        _open++;
    }

    public void Close()
    {
        if (_popup == null) return;
        var p = _popup;
        _popup = null;
        p.IsOpen = false;

        if (_win != null)
        {
            _win.PreviewMouseDown -= OnWindowDown;
            _win.PreviewKeyDown -= OnWindowKey;
            _win.Deactivated -= OnWindowGone;
            _win.LocationChanged -= OnWindowGone;
            _win.SizeChanged -= OnWindowResized;
            _win.StateChanged -= OnWindowGone;
            _win = null;
        }
        _anchor.Unloaded -= OnAnchorUnloaded;
        _open = Math.Max(0, _open - 1);

        var cb = _closed;
        _closed = null;
        if (cb != null) cb();
    }

    // ---------------- Content ----------------

    void Render()
    {
        _list.Children.Clear();
        foreach (var it in _build()) _list.Children.Add(Row(it));
    }

    UIElement Row(DropItem it)
    {
        if (it.Separator)
            return new Border { Height = 1, Margin = new Thickness(6, 4, 6, 4), Background = Theme.Brush("#33FFFFFF") };

        var line = new StackPanel { Orientation = Orientation.Horizontal };
        line.Children.Add(new TextBlock { Text = it.Checked ? "✓" : "", Width = 22, FontSize = 13, Foreground = Theme.Text, VerticalAlignment = VerticalAlignment.Center });
        if (!string.IsNullOrEmpty(it.Dot))
            line.Children.Add(new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = Theme.Brush(it.Dot), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center });
        line.Children.Add(new TextBlock { Text = it.Text, FontSize = 13, Foreground = Theme.Text, VerticalAlignment = VerticalAlignment.Center });

        var row = new Border
        {
            Background = Theme.Transparent,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 7, 18, 7),
            Cursor = Cursors.Hand,
            Child = line
        };
        row.MouseEnter += (s, e) => row.Background = Theme.Hover;
        row.MouseLeave += (s, e) => row.Background = Theme.Transparent;
        var item = it;
        row.MouseLeftButtonUp += (s, e) => { e.Handled = true; Pick(item); };
        return row;
    }

    void Pick(DropItem it)
    {
        if (!it.KeepOpen) Close();     // close first: the action may rebuild the page
        if (it.Click != null)
        {
            try { it.Click(); }
            catch (Exception e) { Log.Write("Drop-down action failed: " + e.Message); }
        }
        if (it.KeepOpen && IsOpen) Render();
    }

    // ---------------- Closing ----------------

    void OnWindowDown(object sender, MouseButtonEventArgs e)
    {
        // On the anchor: its own click handler decides (it toggles). Inside the list: the row handles it.
        if (Inside(e.OriginalSource as DependencyObject)) return;
        Close();
    }

    void OnWindowKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        Close();
        e.Handled = true;
    }

    void OnWindowGone(object sender, EventArgs e) { Close(); }
    void OnWindowResized(object sender, SizeChangedEventArgs e) { Close(); }
    void OnAnchorUnloaded(object sender, RoutedEventArgs e) { Close(); }

    bool Inside(DependencyObject d)
    {
        while (d != null)
        {
            if (ReferenceEquals(d, _anchor) || ReferenceEquals(d, _shell)) return true;
            d = ParentOf(d);
        }
        return false;
    }

    static DependencyObject ParentOf(DependencyObject d)
    {
        if (d is Visual || d is System.Windows.Media.Media3D.Visual3D)
        {
            var p = VisualTreeHelper.GetParent(d);
            if (p != null) return p;
        }
        return LogicalTreeHelper.GetParent(d);
    }
}
