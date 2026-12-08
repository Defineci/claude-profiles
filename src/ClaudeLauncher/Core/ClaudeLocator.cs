using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;

namespace ClaudeLauncher.Core;

/// <summary>Finds the exe and data folder of the Claude desktop app. No path is hardcoded.</summary>
public static class ClaudeLocator
{
    static string _cached;
    static DateTime _lastSearch = DateTime.MinValue;

    public static string FindExe(bool force = false)
    {
        var manual = Settings.Current.ClaudeExe;
        if (!string.IsNullOrWhiteSpace(manual) && File.Exists(manual)) return manual;
        if (!force && _cached != null && File.Exists(_cached)) return _cached;
        // Not found: do not repeat the slow search on every call, wait 60 s
        if (!force && _cached == null && (DateTime.Now - _lastSearch).TotalSeconds < 60) return null;
        _lastSearch = DateTime.Now;
        _cached = FromRegistry() ?? FromKnownPaths() ?? FromPowerShell() ?? FromWindowsApps();
        if (_cached != null) Log.Write("Claude found: " + _cached);
        else Log.Write("Claude app not found.");
        return _cached;
    }

    /// <summary>Microsoft Store (MSIX) install: registry path that needs no administrator rights.</summary>
    public static string FromRegistry()
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
            {
                if (k == null) return null;
                string best = null;
                Version bestV = null;
                foreach (var name in k.GetSubKeyNames())
                {
                    if (!name.StartsWith("Claude_", StringComparison.OrdinalIgnoreCase)) continue;
                    using (var sk = k.OpenSubKey(name))
                    {
                        var root = sk == null ? null : sk.GetValue("PackageRootFolder") as string;
                        if (string.IsNullOrEmpty(root)) continue;
                        var exe = Path.Combine(root, "app", "claude.exe");
                        if (!File.Exists(exe)) continue;
                        Version v;
                        var parts = name.Split('_');
                        Version.TryParse(parts.Length > 1 ? parts[1] : "", out v);
                        if (best == null || (v != null && (bestV == null || v > bestV))) { best = exe; bestV = v; }
                    }
                }
                return best;
            }
        }
        catch { return null; }
    }

    /// <summary>Known locations of classic (Squirrel / exe) installs.</summary>
    public static string FromKnownPaths()
    {
        try
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var cands = new List<string>();
            var sq = Path.Combine(local, "AnthropicClaude");
            if (Directory.Exists(sq))
            {
                foreach (var d in Directory.GetDirectories(sq, "app-*").OrderByDescending(x => x, StringComparer.OrdinalIgnoreCase))
                    cands.Add(Path.Combine(d, "claude.exe"));
                cands.Add(Path.Combine(sq, "claude.exe"));
            }
            cands.Add(Path.Combine(local, "Programs", "Claude", "Claude.exe"));
            cands.Add(Path.Combine(local, "Programs", "claude-desktop", "Claude.exe"));
            cands.Add(Path.Combine(pf, "Claude", "Claude.exe"));
            foreach (var c in cands) if (File.Exists(c)) return c;
        }
        catch { }
        return null;
    }

    /// <summary>Query via Get-AppxPackage (slowest method, used when the registry lookup finds nothing).</summary>
    public static string FromPowerShell()
    {
        try
        {
            var script = "[Console]::OutputEncoding=[Text.Encoding]::UTF8; (Get-AppxPackage -Name Claude | Sort-Object Version -Descending | Select-Object -First 1).InstallLocation";
            var enc = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -EncodedCommand " + enc)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8
            };
            using (var p = Process.Start(psi))
            {
                var outp = p.StandardOutput.ReadToEnd().Trim();
                p.WaitForExit(15000);
                if (outp.Length > 0)
                {
                    var exe = Path.Combine(outp, "app", "claude.exe");
                    if (File.Exists(exe)) return exe;
                }
            }
        }
        catch { }
        return null;
    }

    public static string FromWindowsApps()
    {
        try
        {
            var wa = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
            foreach (var d in Directory.GetDirectories(wa, "Claude_*").OrderByDescending(x => x, StringComparer.OrdinalIgnoreCase))
            {
                var exe = Path.Combine(d, "app", "claude.exe");
                if (File.Exists(exe)) return exe;
            }
        }
        catch { }
        return null;
    }

    // ---------------- Main Claude's data folder ----------------

    public static List<string> MainDataCandidates()
    {
        var list = new List<string>();
        try
        {
            var pk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages");
            if (Directory.Exists(pk))
                foreach (var p in Directory.GetDirectories(pk, "Claude_*"))
                    list.Add(Path.Combine(p, "LocalCache", "Roaming", "Claude"));
        }
        catch { }
        list.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Claude"));
        return list;
    }

    public static string FindMainDataDir()
    {
        var c = MainDataCandidates();
        foreach (var d in c) if (Directory.Exists(Path.Combine(d, "local-agent-mode-sessions"))) return d;
        foreach (var d in c) if (File.Exists(Path.Combine(d, "claude_desktop_config.json"))) return d;
        foreach (var d in c) if (Directory.Exists(d)) return d;
        return null;
    }
}
