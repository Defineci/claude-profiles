using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace ClaudeLauncher.Core;

public class AppSettings
{
    /// <summary>Folder that holds the profiles (profil1, profil2 ... and skills).</summary>
    public string Root { get; set; } = "";
    /// <summary>Empty = find Claude automatically; otherwise use this path.</summary>
    public string ClaudeExe { get; set; } = "";
    public bool ReopenAfterSync { get; set; } = true;
    /// <summary>Add the skill bridge (MCP) to each profile's claude_desktop_config.json.</summary>
    public bool BridgeEnabled { get; set; } = true;
    /// <summary>Also add it to main Claude.</summary>
    public bool BridgeInMain { get; set; } = false;
    /// <summary>Also write the MCP server list to main Claude.</summary>
    public bool McpInMain { get; set; } = false;
    public int RecentMinutes { get; set; } = 30;
    public int OlderMinutes { get; set; } = 60;
    public List<string> DisabledSkills { get; set; } = new List<string>();
    public Dictionary<string, string> ProfileNames { get; set; } = new Dictionary<string, string>();
    public bool TrayHintShown { get; set; } = false;
    /// <summary>UI language: "en" (default) or "tr".</summary>
    public string Language { get; set; } = "en";
    /// <summary>Look for a newer version on GitHub when the app starts.</summary>
    public bool CheckUpdates { get; set; } = true;
    /// <summary>UTC time (ISO 8601) of the last automatic update check.</summary>
    public string LastUpdateCheck { get; set; } = "";
    /// <summary>Latest version the user was already told about (so the balloon shows once).</summary>
    public string NotifiedVersion { get; set; } = "";
}

public static class Settings
{
    static readonly object Gate = new object();
    static AppSettings _cur;
    static readonly JsonSerializerOptions Opt = new JsonSerializerOptions
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static AppSettings Current
    {
        get { lock (Gate) { if (_cur == null) Reload(); return _cur; } }
    }

    public static string Root { get { return Current.Root; } }

    public static void Reload()
    {
        lock (Gate)
        {
            AppSettings s = null;
            try
            {
                if (File.Exists(AppPaths.SettingsFile))
                    s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(AppPaths.SettingsFile, Encoding.UTF8), Opt);
            }
            catch (Exception e) { Log.Write("could not read settings: " + e.Message); }

            bool dirty = (s == null);
            if (s == null) s = new AppSettings();
            if (s.DisabledSkills == null) s.DisabledSkills = new List<string>();
            if (s.ProfileNames == null) s.ProfileNames = new Dictionary<string, string>();
            if (s.Language != "tr") s.Language = "en";
            if (string.IsNullOrWhiteSpace(s.Root)) { s.Root = DefaultRoot(); dirty = true; }
            s.Root = s.Root.Trim().TrimEnd('\\', '/');
            if (s.RecentMinutes < 1) s.RecentMinutes = 30;
            if (s.OlderMinutes <= s.RecentMinutes) s.OlderMinutes = s.RecentMinutes + 30;
            _cur = s;
            if (dirty) Save();
        }
    }

    public static void Save()
    {
        lock (Gate)
        {
            try
            {
                if (_cur == null) return;
                Directory.CreateDirectory(AppPaths.DataDir);
                File.WriteAllText(AppPaths.SettingsFile, JsonSerializer.Serialize(_cur, Opt), AppPaths.Utf8NoBom);
            }
            catch (Exception e) { Log.Write("could not save settings: " + e.Message); }
        }
    }

    /// <summary>Keeps C:\ClaudeProfiles if an earlier version used it, otherwise a per-user folder.</summary>
    static string DefaultRoot()
    {
        const string legacy = @"C:\ClaudeProfiles";
        try { if (Directory.Exists(legacy)) return legacy; } catch { }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeLauncher", "Profiles");
    }

    public static bool IsSkillEnabled(string folderName)
    {
        lock (Gate)
        {
            foreach (var d in Current.DisabledSkills)
                if (string.Equals(d, folderName, StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }
    }

    public static string ProfileName(int n)
    {
        string v;
        return Current.ProfileNames.TryGetValue(n.ToString(), out v) ? v : "";
    }
}
