using System;
using System.IO;
using Microsoft.Win32;

namespace ClaudeLauncher.Core;

/// <summary>
/// "Start with Windows" option. Writes to HKCU\...\Run; shows up in Task Manager > Startup apps
/// and Settings > Apps > Startup. No administrator rights needed.
/// </summary>
public static class StartupManager
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "ClaudeProfiles";
    // Value name used by version 1.x; still recognised and migrated so nobody ends up with two entries.
    const string OldValueName = "ClaudeProfilleri";

    public static bool IsEnabled()
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                if (k == null) return false;
                return !string.IsNullOrEmpty(k.GetValue(ValueName) as string)
                    || !string.IsNullOrEmpty(k.GetValue(OldValueName) as string);
            }
        }
        catch { return false; }
    }

    public static string Set(bool on)
    {
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on)
                {
                    var exe = AppPaths.ExePath;
                    if (string.IsNullOrEmpty(exe)) return Loc.T("App path not found.", "Uygulama yolu bulunamadı.");
                    k.SetValue(ValueName, "\"" + exe + "\" --minimized");
                }
                else k.DeleteValue(ValueName, false);
                k.DeleteValue(OldValueName, false);
            }
            return null;
        }
        catch (Exception e) { return e.Message; }
    }

    /// <summary>
    /// For a moved exe: points the registry entry at the current path. Also migrates the old (1.x) value name
    /// to the new one.
    /// </summary>
    public static void RepairIfNeeded()
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (k == null) return;
                var v = k.GetValue(ValueName) as string;
                var old = k.GetValue(OldValueName) as string;
                if (string.IsNullOrEmpty(v) && string.IsNullOrEmpty(old)) return;
                var want = "\"" + AppPaths.ExePath + "\" --minimized";
                if (!string.Equals(v, want, StringComparison.OrdinalIgnoreCase)) k.SetValue(ValueName, want);
                if (old != null) k.DeleteValue(OldValueName, false);
            }
        }
        catch { }
    }

    // ---------------- Legacy PowerShell launcher ----------------

    public static string LegacyShortcutPath()
    {
        try
        {
            var p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "ClaudeBaslatici.lnk");
            return File.Exists(p) ? p : null;
        }
        catch { return null; }
    }

    public static string RemoveLegacyShortcut()
    {
        try
        {
            var p = LegacyShortcutPath();
            if (p != null) File.Delete(p);
            return null;
        }
        catch (Exception e) { return e.Message; }
    }
}
