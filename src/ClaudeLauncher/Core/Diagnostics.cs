using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;

namespace ClaudeLauncher.Core;

/// <summary>
/// Diagnostic report that can be copied with one click when something goes wrong. Contains no account/session info:
/// only paths, folder names and settings key names.
/// </summary>
public static class Diagnostics
{
    public static string Build()
    {
        var sb = new StringBuilder();
        Action<string> L = s => sb.AppendLine(s);

        L("=== " + AppPaths.AppName + " diagnostics report ===");
        L("Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        L("Version: " + AppPaths.Version);
        L("OS: " + RuntimeInformation.OSDescription + " / " + RuntimeInformation.OSArchitecture);
        L("App: " + AppPaths.ExePath);
        L("Data folder: " + AppPaths.DataDir);
        L("");

        L("[Profile folder]");
        var root = Settings.Root;
        L("Root: " + root + (Directory.Exists(root) ? "" : "   (MISSING)"));
        try
        {
            var running = ProfileManager.RunningNumbers();
            var nums = ProfileManager.Numbers();
            L("Profiles: " + (nums.Count == 0 ? "(none)" : string.Join(", ", nums.Select(n => n + (running.Contains(n) ? "*" : "")))) + "   (* = open)");
        }
        catch (Exception e) { L("Could not list profiles: " + e.Message); }
        L("");

        L("[Claude app]");
        L("Selected/found exe: " + (ClaudeLocator.FindExe(true) ?? "NOT FOUND"));
        L("Manually chosen path: " + (string.IsNullOrEmpty(Settings.Current.ClaudeExe) ? "(none, automatic)" : Settings.Current.ClaudeExe));
        L("  registry: " + (ClaudeLocator.FromRegistry() ?? "-"));
        L("  known paths: " + (ClaudeLocator.FromKnownPaths() ?? "-"));
        L("  Get-AppxPackage: " + (ClaudeLocator.FromPowerShell() ?? "-"));
        L("");

        L("[Main Claude data folder candidates]");
        foreach (var c in ClaudeLocator.MainDataCandidates())
        {
            if (!Directory.Exists(c)) { L("- " + c + "   (missing)"); continue; }
            string items;
            try { items = string.Join(", ", Directory.GetFileSystemEntries(c).Select(Path.GetFileName).Take(40)); }
            catch (Exception e) { items = "could not read: " + e.Message; }
            L("- " + c);
            L("    contents: " + items);
        }
        L("Chosen: " + (ClaudeLocator.FindMainDataDir() ?? "(not found)"));
        L("");

        L("[Running claude.exe processes]");
        try
        {
            var procs = ProcessUtil.GetClaudeProcesses();
            L("Read method: " + ProcessUtil.LastMethod + "   count: " + procs.Count);
            foreach (var p in procs.Take(30))
            {
                var cl = p.CommandLine == null ? "(could not read)" : p.CommandLine;
                if (cl.Length > 220) cl = cl.Substring(0, 220) + "…";
                L("- pid " + p.Pid + " -> profile " + ProcessUtil.ProfileNumberFromCommandLine(p.CommandLine, root) + " | " + cl);
            }
        }
        catch (Exception e) { L("Process read error: " + e.Message); }
        L("");

        L("[Skill bridge]");
        L("Bridge enabled: " + Settings.Current.BridgeEnabled + "   also in main Claude: " + Settings.Current.BridgeInMain);
        try
        {
            var st = SyncService.GetBridgeStatus();
            L("Connected in profiles: " + st.Connected + "/" + st.Total + "   (outdated path: " + st.Stale + ")");
            L("Main Claude: " + st.Main);
            foreach (var n in ProfileManager.Numbers())
                L("  profil" + n + ": " + McpConfig.Status(McpConfig.ConfigOf(ProfileManager.DirOf(n)), n) + "   keys: " + McpKeys(McpConfig.ConfigOf(ProfileManager.DirOf(n))));
            var main = ClaudeLocator.FindMainDataDir();
            if (main != null) L("  main: keys: " + McpKeys(McpConfig.ConfigOf(main)));
        }
        catch (Exception e) { L("Could not get bridge status: " + e.Message); }
        L("");

        L("[MCP server list]");
        try
        {
            var mcp = McpLibrary.Load();
            L("Servers in the list (" + mcp.Count + "): " + string.Join(", ", mcp.Select(k => k.Key)) + "   also in main Claude: " + Settings.Current.McpInMain);
            foreach (var c in ClaudeLocator.MainDataCandidates())
            {
                var cfg = McpConfig.ConfigOf(c);
                L("  scanned main folder: " + c + "   config: " + (File.Exists(cfg) ? "yes" : "no") + "   backups: " + (Directory.Exists(c) ? Directory.GetFiles(c, "claude_desktop_config.json.bak*").Length : 0));
            }
        }
        catch (Exception e) { L("Could not get the MCP list: " + e.Message); }
        L("");

        L("[Skill library]");
        L("Folder: " + SkillLibrary.Dir);
        try
        {
            var list = SkillLibrary.List();
            if (list.Count == 0) L("(empty)");
            foreach (var s in list)
                L("- " + s.Id + (s.Enabled ? "" : " [disabled]") + " | " + s.FileCount + " files, " + SkillLibrary.FormatSize(s.Bytes) + " | " + Trim(s.Description, 90));
        }
        catch (Exception e) { L("Could not get the skill list: " + e.Message); }
        L("");

        L("[Startup]");
        L("Start with Windows: " + StartupManager.IsEnabled());
        L("Legacy launcher shortcut: " + (StartupManager.LegacyShortcutPath() ?? "none"));
        L("");

        L("[Log - last 40 lines]");
        L(Log.Tail(40));
        return sb.ToString();
    }

    static string Trim(string s, int max)
    {
        if (s == null) return "";
        s = s.Replace("\r", " ").Replace("\n", " ");
        return s.Length <= max ? s : s.Substring(0, max) + "…";
    }

    /// <summary>Server names under mcpServers (not their values).</summary>
    static string McpKeys(string configPath)
    {
        try
        {
            if (!File.Exists(configPath)) return "(no file)";
            var root = JsonNode.Parse(File.ReadAllText(configPath, Encoding.UTF8), null,
                new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject;
            var s = root == null ? null : root["mcpServers"] as JsonObject;
            if (s == null) return "(no mcpServers)";
            return string.Join(", ", s.Select(kv => kv.Key));
        }
        catch (Exception e) { return "could not read: " + e.Message; }
    }
}
