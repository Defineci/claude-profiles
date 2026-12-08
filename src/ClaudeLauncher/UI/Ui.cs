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

    public static Border Card(UIElement child, double pad = 18)
    {
        return new Border
        {
            Background = Theme.Card,
            BorderBrush = Theme.Line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(pad),
            Child = child
        };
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
