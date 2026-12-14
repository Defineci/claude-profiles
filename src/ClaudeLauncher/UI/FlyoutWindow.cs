using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using ClaudeLauncher.Core;

namespace ClaudeLauncher.UI;

/// <summary>
/// Borderless, rounded-corner window opened from the taskbar icon (the left-click panel and right-click menu are built on top of it).
/// It slides out from the taskbar edge and slides back the same way when it loses focus.
/// </summary>
public abstract class FlyoutWindow : Window
{
    enum Edge { Bottom, Top, Left, Right }

    protected readonly Border Shell;
    readonly TranslateTransform _slide = new TranslateTransform();
    readonly DispatcherTimer _hideTimer;
    bool _hiding;
    Action _after;
    Edge _edge = Edge.Bottom;
    double _anchorX, _anchorY;

    /// <summary>Keeps the panel from closing on focus loss while a menu/dialog is open.</summary>
    public bool KeepOpen;
    public DateTime LastHide = DateTime.MinValue;
    public bool IsHiding { get { return _hiding; } }

    protected FlyoutWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        FontFamily = Theme.UiFont;
        Title = Loc.T("Claude Profiles", "Claude Profilleri");

        Shell = new Border
        {
            Margin = new Thickness(14),
            CornerRadius = new CornerRadius(16),
            Background = Theme.FlyoutBg,
            BorderBrush = Theme.FlyoutLine,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10),
            RenderTransform = _slide,
            Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 2, Opacity = 0.45 }
        };
        Content = Shell;

        _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(240) };
        _hideTimer.Tick += (s, e) =>
        {
            _hideTimer.Stop();
            if (!_hiding) return;
            _hiding = false;
            Hide();
            var a = _after;
            _after = null;
            if (a != null) a();
        };

        Deactivated += (s, e) => { if (!KeepOpen) HideAnimated(); };
        KeyDown += (s, e) => { if (e.Key == Key.Escape) HideAnimated(); };
        SizeChanged += (s, e) => { if (IsVisible && !_hiding) Place(); };
        Closing += (s, e) => { if (!App.Quitting) { e.Cancel = true; HideAnimated(); } };
    }

    /// <summary>(Re)builds the content; called before every show. Must be quick: it runs on the UI thread while the user waits.</summary>
    protected abstract void BuildContent();

    /// <summary>Called right after the panel has been shown; a place to refresh slow data in the background.</summary>
    protected virtual void OnShown() { }

    // ---------------- Position ----------------

    double ToDip(double px)
    {
        try { return px / VisualTreeHelper.GetDpi(this).DpiScaleX; }
        catch { return px; }
    }

    static Edge DetectEdge()
    {
        var wa = SystemParameters.WorkArea;
        double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight;
        if (wa.Top > 1) return Edge.Top;
        if (wa.Left > 1) return Edge.Left;
        if (wa.Right < sw - 1) return Edge.Right;
        return Edge.Bottom;
    }

    static double Clamp(double v, double min, double max)
    {
        if (max < min) return min;
        return v < min ? min : (v > max ? max : v);
    }

    void Place()
    {
        const double gap = 4;
        var wa = SystemParameters.WorkArea;
        double w = ActualWidth, h = ActualHeight;
        switch (_edge)
        {
            case Edge.Bottom:
                Left = Clamp(_anchorX - w / 2, wa.Left - 6, wa.Right - w + 6);
                Top = wa.Bottom - h + gap;
                break;
            case Edge.Top:
                Left = Clamp(_anchorX - w / 2, wa.Left - 6, wa.Right - w + 6);
                Top = wa.Top - gap;
                break;
            case Edge.Left:
                Left = wa.Left - gap;
                Top = Clamp(_anchorY - h / 2, wa.Top - 6, wa.Bottom - h + 6);
                break;
            default:
                Left = wa.Right - w + gap;
                Top = Clamp(_anchorY - h / 2, wa.Top - 6, wa.Bottom - h + 6);
                break;
        }
    }

    // ---------------- Animation ----------------

    DependencyProperty SlideProp { get { return (_edge == Edge.Left || _edge == Edge.Right) ? TranslateTransform.XProperty : TranslateTransform.YProperty; } }

    double Dist()
    {
        bool horiz = (_edge == Edge.Left || _edge == Edge.Right);
        double d = Math.Ceiling(horiz ? ActualWidth : ActualHeight);
        return (_edge == Edge.Top || _edge == Edge.Left) ? -d : d;
    }

    void ClearAnimations()
    {
        _slide.BeginAnimation(TranslateTransform.XProperty, null);
        _slide.BeginAnimation(TranslateTransform.YProperty, null);
        Shell.BeginAnimation(UIElement.OpacityProperty, null);
    }

    void AnimateIn()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var slide = new DoubleAnimation(Dist(), 0, new Duration(TimeSpan.FromMilliseconds(300))) { EasingFunction = ease };
        _slide.BeginAnimation(SlideProp, slide);
        var fade = new DoubleAnimation(0, 1, new Duration(TimeSpan.FromMilliseconds(200)));
        Shell.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    void AnimateOut()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
        var slide = new DoubleAnimation { To = Dist(), Duration = new Duration(TimeSpan.FromMilliseconds(220)), EasingFunction = ease };
        _slide.BeginAnimation(SlideProp, slide);
        var fade = new DoubleAnimation { To = 0, Duration = new Duration(TimeSpan.FromMilliseconds(200)) };
        Shell.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    // ---------------- Show / hide ----------------

    /// <summary>Slides open from the taskbar edge, relative to the given screen point (pixels).</summary>
    public void ShowFlyout(double anchorXpx, double anchorYpx)
    {
        _hideTimer.Stop();
        _hiding = false;
        _after = null;
        BuildContent();
        ClearAnimations();
        _edge = DetectEdge();

        // Starts far outside the window and invisible; once the size is measured, it is positioned and slides in
        _slide.X = 0; _slide.Y = 0;
        if (_edge == Edge.Left || _edge == Edge.Right) _slide.X = _edge == Edge.Left ? -2000 : 2000;
        else _slide.Y = _edge == Edge.Top ? -2000 : 2000;
        Shell.Opacity = 0;

        Show();
        UpdateLayout();
        _anchorX = ToDip(anchorXpx);
        _anchorY = ToDip(anchorYpx);
        Place();
        AnimateIn();
        Activate();
        try { NativeMethods.SetForegroundWindow(new WindowInteropHelper(this).Handle); } catch { }
        OnShown();
    }

    /// <summary>Closes with an animation; if after is given, it runs once the panel has fully closed.</summary>
    public void HideAnimated(Action after = null)
    {
        LastHide = DateTime.Now;
        if (!IsVisible)
        {
            if (after != null) after();
            return;
        }
        if (_hiding)
        {
            if (after != null) _after = after;
            return;
        }
        _hiding = true;
        _after = after;
        AnimateOut();
        _hideTimer.Stop();
        _hideTimer.Start();
    }

    /// <summary>Refreshes the content while the panel is open (e.g. a profile was opened/closed).</summary>
    public void RefreshContent()
    {
        if (!IsVisible || _hiding) return;
        BuildContent();
        UpdateLayout();
        Place();
    }
}
