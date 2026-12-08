using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using ClaudeLauncher.Core;

namespace ClaudeLauncher.UI;

/// <summary>Claude's own icon (from the installed exe) and this app's embedded icon.</summary>
public static class Icons
{
    static BitmapSource _claude;
    static bool _claudeTried;
    static BitmapSource _app;

    /// <summary>The installed Claude's icon. Null if not found (the UI draws an orange fallback box).</summary>
    public static BitmapSource Claude
    {
        get
        {
            if (!_claudeTried)
            {
                _claudeTried = true;
                var exe = ClaudeLocator.FindExe();
                if (exe != null) _claude = Extract(exe);
            }
            return _claude;
        }
    }

    public static void ResetClaude() { _claudeTried = false; _claude = null; }

    static BitmapSource Extract(string exe)
    {
        try
        {
            var h = new IntPtr[1];
            var ids = new uint[1];
            uint n = NativeMethods.PrivateExtractIcons(exe, 0, 128, 128, h, ids, 1, 0);
            if (n > 0 && h[0] != IntPtr.Zero)
            {
                var src = Imaging.CreateBitmapSourceFromHIcon(h[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                NativeMethods.DestroyIcon(h[0]);
                return src;
            }
        }
        catch { }
        try
        {
            using (var ic = System.Drawing.Icon.ExtractAssociatedIcon(exe))
            {
                var src = Imaging.CreateBitmapSourceFromHIcon(ic.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
        }
        catch { }
        return null;
    }

    static Stream OpenAppIconStream()
    {
        return Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico");
    }

    /// <summary>Largest frame of the embedded app icon, for the window and sidebar.</summary>
    public static BitmapSource App
    {
        get
        {
            if (_app != null) return _app;
            try
            {
                using (var s = OpenAppIconStream())
                {
                    var dec = new IconBitmapDecoder(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    var best = dec.Frames.OrderByDescending(f => f.PixelWidth).First();
                    best.Freeze();
                    _app = best;
                }
            }
            catch { _app = null; }
            return _app;
        }
    }

    /// <summary>For the taskbar icon (at the system's small icon size).</summary>
    public static System.Drawing.Icon TrayIcon()
    {
        try
        {
            using (var s = OpenAppIconStream())
                return new System.Drawing.Icon(s, System.Windows.Forms.SystemInformation.SmallIconSize);
        }
        catch { return System.Drawing.SystemIcons.Application; }
    }
}
