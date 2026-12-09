using System;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ClaudeLauncher.Core;

/// <summary>
/// Adds/removes the "claude-skills" bridge in the profiles' claude_desktop_config.json.
/// The bridge is this app itself: ClaudeProfiles.exe --mcp
/// </summary>
public static class McpConfig
{
    public const string ServerName = "claude-skills";

    static readonly JsonDocumentOptions ParseOpt = new JsonDocumentOptions
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    static readonly JsonSerializerOptions WriteOpt = new JsonSerializerOptions
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    internal static JsonObject ReadRoot(string path, out string error)
    {
        error = null;
        if (!File.Exists(path)) return new JsonObject();
        string txt = File.ReadAllText(path, Encoding.UTF8);
        if (string.IsNullOrWhiteSpace(txt)) return new JsonObject();
        try
        {
            var root = JsonNode.Parse(txt, null, ParseOpt) as JsonObject;
            if (root == null) { error = Loc.T("unexpected format", "beklenmeyen biçim"); return null; }
            return root;
        }
        catch (Exception e) { error = Loc.T("could not read JSON: ", "JSON okunamadı: ") + e.Message; return null; }
    }

    /// <summary>
    /// Is this entry our bridge, pointing at this exe? profile &gt; 0: it must also carry "--profile N";
    /// profile == 0: just "--mcp"; profile &lt; 0: any profile argument is accepted.
    /// </summary>
    static bool IsOurs(JsonObject entry, string exe, int profile)
    {
        if (entry == null) return false;
        var cmd = entry["command"] == null ? null : entry["command"].ToString();
        if (!string.Equals(cmd, exe, StringComparison.OrdinalIgnoreCase)) return false;
        var args = entry["args"] as JsonArray;
        if (args == null || args.Count < 1 || args[0] == null || args[0].ToString() != "--mcp") return false;
        if (profile < 0) return true;
        if (profile == 0) return args.Count == 1;
        return args.Count == 3 && args[1] != null && args[1].ToString() == "--profile"
            && args[2] != null && args[2].ToString() == profile.ToString();
    }

    /// <summary>
    /// Adds the bridge (leaves it alone if it is already correct). profile = the profile number the config belongs to
    /// (the bridge needs it to know which skills it may offer); 0 = main Claude. Returns null on success, otherwise an error message.
    /// </summary>
    public static string EnsureBridge(string configPath, int profile = 0)
    {
        try
        {
            var exe = AppPaths.ExePath;
            if (string.IsNullOrEmpty(exe)) return Loc.T("App path not found.", "Uygulama yolu bulunamadı.");
            string err;
            var root = ReadRoot(configPath, out err);
            if (root == null) return err + Loc.T(" (file left untouched)", " (dosyaya dokunulmadı)");

            var servers = root["mcpServers"] as JsonObject;
            if (servers == null) { servers = new JsonObject(); root["mcpServers"] = servers; }
            if (IsOurs(servers[ServerName] as JsonObject, exe, profile)) return null;

            var entry = new JsonObject();
            entry["command"] = exe;
            entry["args"] = profile > 0 ? new JsonArray("--mcp", "--profile", profile.ToString()) : new JsonArray("--mcp");
            servers[ServerName] = entry;

            WriteRoot(configPath, root);
            return null;
        }
        catch (Exception e) { return e.Message; }
    }

    /// <summary>
    /// Writes the config file. Makes a backup before writing: the first (oldest) backup always stays as ".bak",
    /// and a dated backup (".bak-yyyyMMdd-HHmmss") is made before every write; the latest 8 are kept.
    /// </summary>
    internal static void WriteRoot(string path, JsonObject root)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        SafeBackup(path);
        File.WriteAllText(path, root.ToJsonString(WriteOpt), AppPaths.Utf8NoBom);
    }

    public static void SafeBackup(string path)
    {
        try
        {
            if (!File.Exists(path)) return;
            var first = path + ".bak";
            if (!File.Exists(first)) File.Copy(path, first);
            var stamp = path + ".bak-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            if (!File.Exists(stamp)) File.Copy(path, stamp);
            var olds = Directory.GetFiles(Path.GetDirectoryName(path), Path.GetFileName(path) + ".bak-*");
            Array.Sort(olds, StringComparer.Ordinal);
            for (int i = 0; i < olds.Length - 8; i++) { try { File.Delete(olds[i]); } catch { } }
        }
        catch (Exception e) { Log.Write("backup failed (" + path + "): " + e.Message); }
    }

    public static string RemoveBridge(string configPath)
    {
        try
        {
            if (!File.Exists(configPath)) return null;
            string err;
            var root = ReadRoot(configPath, out err);
            if (root == null) return err;
            var servers = root["mcpServers"] as JsonObject;
            if (servers == null || !servers.ContainsKey(ServerName)) return null;
            servers.Remove(ServerName);
            WriteRoot(configPath, root);
            return null;
        }
        catch (Exception e) { return e.Message; }
    }

    /// <summary>"ok" connected, "stale" connected but the app path is outdated, "none" not connected, "missing" file does not exist, "error" unreadable.</summary>
    public static string Status(string configPath, int profile = -1)
    {
        try
        {
            if (!File.Exists(configPath)) return "missing";
            string err;
            var root = ReadRoot(configPath, out err);
            if (root == null) return "error";
            var servers = root["mcpServers"] as JsonObject;
            if (servers == null || !servers.ContainsKey(ServerName)) return "none";
            return IsOurs(servers[ServerName] as JsonObject, AppPaths.ExePath, profile) ? "ok" : "stale";
        }
        catch { return "error"; }
    }

    public static string ConfigOf(string profileOrDataDir)
    {
        return Path.Combine(profileOrDataDir, "claude_desktop_config.json");
    }
}
