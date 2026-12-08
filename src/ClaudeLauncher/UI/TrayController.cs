using System;
using System.Reflection;
using ClaudeLauncher.Core;
using WF = System.Windows.Forms;

namespace ClaudeLauncher.UI;

/// <summary>Taskbar tray icon: left-click opens the profile panel, right-click opens the menu.</summary>
public class TrayController : IDisposable
{
    readonly WF.NotifyIcon _icon;
    public readonly ProfilePanel Panel = new ProfilePanel();
    public readonly TrayMenu Menu = new TrayMenu();

    public TrayController()
    {
        _icon = new WF.NotifyIcon
        {
            Icon = Icons.TrayIcon(),
            Text = AppPaths.AppName,
            Visible = false
        };
        _icon.MouseUp += OnMouseUp;
        _icon.Visible = true;
    }

    void OnMouseUp(object sender, WF.MouseEventArgs e)
    {
        try
        {
            if (e.Button == WF.MouseButtons.Left) Toggle(Panel, Menu);
            else if (e.Button == WF.MouseButtons.Right) Toggle(Menu, Panel);
        }
        catch (Exception ex) { Log.Write("Tray click error: " + ex); }
    }

    void Toggle(FlyoutWindow target, FlyoutWindow other)
    {
        if (other.IsVisible && !other.IsHiding) other.HideAnimated();
        if (target.IsVisible && !target.IsHiding) { target.HideAnimated(); return; }
        // Clicking the icon must not close the panel through focus loss and immediately reopen it
        if ((DateTime.Now - target.LastHide).TotalMilliseconds < 400) return;
        double x, y;
        AnchorPoint(out x, out y);
        target.ShowFlyout(x, y);
    }

    /// <summary>Screen position of the icon (pixels). Falls back to the mouse cursor position if unavailable.</summary>
    void AnchorPoint(out double x, out double y)
    {
        var r = TryGetRect();
        if (r != null)
        {
            x = (r[0] + r[2]) / 2.0;
            y = (r[1] + r[3]) / 2.0;
            return;
        }
        var p = WF.Cursor.Position;
        x = p.X;
        y = p.Y;
    }

    int[] TryGetRect()
    {
        try
        {
            var flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var t = typeof(WF.NotifyIcon);
            var wf = t.GetField("_window", flags) ?? t.GetField("window", flags);
            var idf = t.GetField("_id", flags) ?? t.GetField("id", flags);
            if (wf == null || idf == null) return null;
            var wnd = wf.GetValue(_icon) as WF.NativeWindow;
            var id = idf.GetValue(_icon);
            if (wnd == null || id == null) return null;
            return NativeMethods.GetTrayRect(wnd.Handle, Convert.ToUInt32(id));
        }
        catch { return null; }
    }

    public void Balloon(string title, string text)
    {
        try { _icon.ShowBalloonTip(4000, title, text, WF.ToolTipIcon.Info); }
        catch { }
    }

    public void Dispose()
    {
        try { _icon.Visible = false; _icon.Dispose(); } catch { }
    }
}
