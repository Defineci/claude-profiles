using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClaudeLauncher.Core;

namespace ClaudeLauncher.UI;

/// <summary>Small helpers that reduce repetition when building the UI in code.</summary>
public static class Ui
{
    public static TextBlock Text(string t, double size = 13, Brush fg = null, bool bold = false, bool wrap = false)
    {
        var tb = new TextBlock
        {
            Text = t,
            FontSize = size,
            Foreground = fg ?? Theme.Text,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (!wrap) tb.TextTrimming = TextTrimming.CharacterEllipsis;
        return tb;
    }

    public static TextBlock Muted(string t, double size = 12.5, bool wrap = true)
    {
        return Text(t, size, Theme.Muted, false, wrap);
    }

    public static TextBlock Icon(string glyph, double size = 16, Brush fg = null)
    {
        return new TextBlock
        {
            Text = glyph,
            FontFamily = Theme.IconFont,
            FontSize = size,
            Foreground = fg ?? Theme.Text,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
    }

    public static StackPanel Row(params UIElement[] kids)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var k in kids) sp.Children.Add(k);
        return sp;
    }

    public static StackPanel Col(params UIElement[] kids)
    {
        var sp = new StackPanel { Orientation = Orientation.Vertical };
        foreach (var k in kids) sp.Children.Add(k);
        return sp;
    }

    /// <summary>Button. style: BtnGhost | BtnPrimary | BtnDanger.</summary>
    public static Button Btn(string text, Action click, string glyph = null, string style = "BtnGhost")
    {
        var b = new Button { Style = Theme.Style(style) };
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        if (glyph != null)
        {
            var ic = Icon(glyph, 14, null);
            ic.ClearValue(TextBlock.ForegroundProperty);   // let the Foreground in the button template decide the color
            ic.Margin = new Thickness(0, 0, 8, 0);
            row.Children.Add(ic);
        }
        var tb = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(tb);
        b.Content = row;
        if (click != null) b.Click += (s, e) => click();
        return b;
    }

    public static Button IconBtn(string glyph, string tip, Action click, string style = "BtnIcon")
    {
        var b = new Button { Style = Theme.Style(style), ToolTip = tip };
        var ic = new TextBlock
        {
            Text = glyph,
            FontFamily = Theme.IconFont,
            FontSize = 15,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        b.Content = ic;
        if (click != null) b.Click += (s, e) => click();
        return b;
    }

    public static Border Card(UIElement child, double pad = 18, bool hover = false)
    {
        var b = new Border
        {
            Background = Theme.CardFill,
            BorderBrush = Theme.Line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(pad),
            Child = child
        };
        if (hover)
        {
            b.MouseEnter += (s, e) => b.Background = Theme.CardHover;
            b.MouseLeave += (s, e) => b.Background = Theme.CardFill;
        }
        return b;
    }

    static readonly SolidColorBrush RowHoverBrush = Theme.Brush("#0FFFFFFF");

    /// <summary>Wraps a list row so it gets a soft highlight under the mouse.</summary>
    public static Border HoverRow(UIElement child)
    {
        var b = new Border { CornerRadius = new CornerRadius(12), Background = Brushes.Transparent, Child = child };
        b.MouseEnter += (s, e) => b.Background = RowHoverBrush;
        b.MouseLeave += (s, e) => b.Background = Brushes.Transparent;
        return b;
    }

    /// <summary>Small rounded label with a tinted background; hex is #RRGGBB. dot = a small filled circle in front of the text.</summary>
    public static Border Pill(string text, string hex, bool dot = false, double fontSize = 11.5)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (dot)
            row.Children.Add(new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), Background = Theme.Brush(hex), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(new TextBlock { Text = text, FontSize = fontSize, FontWeight = FontWeights.SemiBold, Foreground = Theme.Brush(hex), VerticalAlignment = VerticalAlignment.Center });
        return new Border
        {
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(9, 3, 9, 3),
            Background = Theme.Tint(hex, "26"),
            VerticalAlignment = VerticalAlignment.Center,
            Child = row
        };
    }

    /// <summary>A list heading: title with an optional small count label next to it.</summary>
    public static StackPanel SectionHeader(string title, string pill)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 6, 0, 10) };
        row.Children.Add(Text(title, 15, null, true));
        if (!string.IsNullOrEmpty(pill))
        {
            var p = Pill(pill, Theme.MutedHex);
            p.Margin = new Thickness(10, 0, 0, 0);
            row.Children.Add(p);
        }
        return row;
    }

    /// <summary>Friendly empty-state card: round icon, title and a short explanation.</summary>
    public static Border Empty(string glyph, string title, string text)
    {
        var circle = new Border
        {
            Width = 64,
            Height = 64,
            CornerRadius = new CornerRadius(32),
            Background = Theme.Tint(Theme.AccentHex, "22"),
            BorderBrush = Theme.Tint(Theme.AccentHex, "44"),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 6, 0, 14),
            Child = Icon(glyph, 26, Theme.Accent)
        };
        var t1 = Text(title, 17, null, true);
        t1.HorizontalAlignment = HorizontalAlignment.Center;
        t1.Margin = new Thickness(0, 0, 0, 6);
        var t2 = Muted(text, 13);
        t2.TextAlignment = TextAlignment.Center;
        t2.MaxWidth = 520;
        t2.HorizontalAlignment = HorizontalAlignment.Center;
        return Card(Col(circle, t1, t2), 34);
    }

    public static Border Divider(double vMargin = 10)
    {
        return new Border { Height = 1, Background = Theme.Line, Margin = new Thickness(0, vMargin, 0, vMargin) };
    }

    public static CheckBox Toggle(bool isOn, Action<bool> changed)
    {
        var c = new CheckBox { Style = Theme.Style("Toggle"), IsChecked = isOn };
        if (changed != null)
        {
            c.Checked += (s, e) => changed(true);
            c.Unchecked += (s, e) => changed(false);
        }
        return c;
    }

    /// <summary>Setting row: title + description on the left, control on the right.</summary>
    public static Grid SettingRow(string title, string desc, UIElement control)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = Col(Text(title, 14, null, true), Muted(desc));
        left.Margin = new Thickness(0, 0, 18, 0);
        left.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(left, 0);
        g.Children.Add(left);
        if (control is FrameworkElement fe) fe.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 1);
        g.Children.Add(control);
        return g;
    }

    /// <summary>Round badge (number, small status dot, etc.).</summary>
    public static Border Badge(string text, string hex, double size, double fontSize)
    {
        var tb = new TextBlock
        {
            Text = text,
            Foreground = Brushes.White,
            FontWeight = FontWeights.Bold,
            FontSize = fontSize,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        return new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size / 2),
            Background = Theme.Brush(hex),
            Child = tb
        };
    }

    public static string Ago(DateTime? t)
    {
        if (!t.HasValue) return "";
        var d = DateTime.Now - t.Value;
        if (d.TotalMinutes < 1) return Loc.T("just now", "az önce");
        if (d.TotalMinutes < 60) return (int)d.TotalMinutes + Loc.T(" min ago", " dk önce");
        if (d.TotalHours < 24) return (int)d.TotalHours + Loc.T(" h ago", " sa önce");
        return t.Value.ToString("dd.MM HH:mm");
    }
}
