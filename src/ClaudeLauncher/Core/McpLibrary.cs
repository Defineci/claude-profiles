using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ClaudeLauncher.Core;

/// <summary>An MCP server found during import.</summary>
public class McpFound
{
    public string Name;
    public JsonObject Entry;
    public string Source;
}

/// <summary>
/// The app's own MCP server list (%LOCALAPPDATA%\ClaudeLauncher\mcp-servers.json).
/// The servers in it are written to the claude_desktop_config.json of every profile.
/// </summary>
public static class McpLibrary
{
    static readonly object Gate = new object();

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

    public static string FilePath { get { return Path.Combine(AppPaths.DataDir, "mcp-servers.json"); } }

    // ---------------- List file ----------------

    /// <summary>Saved servers (name → settings). Returns an empty list if the file does not exist. The returned object is independent and can be modified.</summary>
    public static JsonObject Load()
    {
        lock (Gate)
        {
            try
            {
                if (!File.Exists(FilePath)) return new JsonObject();
                var root = JsonNode.Parse(File.ReadAllText(FilePath, Encoding.UTF8), null, ParseOpt) as JsonObject;
                var s = root == null ? null : root["mcpServers"] as JsonObject;
                return s == null ? new JsonObject() : (JsonObject)s.DeepClone();
            }
            catch (Exception e)
            {
                Log.Write("could not read MCP list: " + e.Message);
                try { File.Copy(FilePath, FilePath + ".bozuk", true); } catch { }
                return new JsonObject();
            }
        }
    }

    static void Save(JsonObject servers)
    {
        lock (Gate)
        {
            Directory.CreateDirectory(AppPaths.DataDir);
            var root = new JsonObject();
            root["mcpServers"] = servers.DeepClone();
            File.WriteAllText(FilePath, root.ToJsonString(WriteOpt), AppPaths.Utf8NoBom);
        }
    }

    /// <summary>Adds the servers; replaces an existing one with the same name.</summary>
    public static void Upsert(IEnumerable<KeyValuePair<string, JsonObject>> items)
    {
        lock (Gate)
        {
            var all = Load();
            foreach (var kv in items) all[kv.Key] = kv.Value.DeepClone();
            Save(all);
        }
    }

    public static bool Remove(string name)
    {
        lock (Gate)
        {
            var all = Load();
            if (!all.ContainsKey(name)) return false;
            all.Remove(name);
            Save(all);
            Scope.ForgetMcp(name);
            return true;
        }
    }

    /// <summary>Short summary for display in the list: command + arguments (environment variables/keys are not shown).</summary>
    public static string Summary(JsonObject e)
    {
        if (e == null) return "";
        var sb = new StringBuilder();
        sb.Append(e["command"] == null ? "" : e["command"].ToString());
        var args = e["args"] as JsonArray;
        if (args != null)
            foreach (var a in args) { sb.Append(' '); sb.Append(a == null ? "" : a.ToString()); }
        return sb.ToString();
    }

    // ---------------- Parsing pasted text ----------------

    /// <summary>
    /// Converts text pasted by the user into servers. Accepted formats:
    /// full config ({"mcpServers": {...}}), servers only ({"name": {...}} or "name": {...}),
    /// a single server ({"command": ...} — needs the name box) and a plain command line (npx -y package — needs the name box).
    /// Returns null on success, otherwise an error message to show to the user.
    /// </summary>
    public static string Parse(string text, string nameHint, List<KeyValuePair<string, JsonObject>> result)
    {
        if (string.IsNullOrWhiteSpace(text)) return Loc.T("First paste the server's code or command into the box.", "Önce kutuya sunucunun kodunu ya da komutunu yapıştır.");
        var t = text.Trim().Replace('“', '"').Replace('”', '"').Replace('‘', '\'').Replace('’', '\'');
        nameHint = (nameHint ?? "").Trim();

        JsonObject obj = null;
        string jsonErr = null;
        // Tolerate copy/paste flaws: trailing comma, missing closing brace, missing outer braces
        var core = t.TrimEnd(' ', '\t', '\r', '\n', ',');
        var tries = new List<string> { t, core };
        if (core.StartsWith("{")) { tries.Add(core + "}"); tries.Add(core + "}}"); }
        else tries.Add("{" + core + "}");
        foreach (var c in tries)
        {
            try
            {
                obj = JsonNode.Parse(c, null, ParseOpt) as JsonObject;
                if (obj != null) break;
            }
            catch (Exception e) { if (jsonErr == null) jsonErr = e.Message; }
        }

        if (obj != null)
        {
            var servers = obj["mcpServers"] as JsonObject;
            if (servers != null) return Collect(servers, result);
            if (obj["command"] != null || obj["url"] != null)
            {
                if (nameHint.Length == 0) return Loc.T("You pasted a single server. Give it a name in the \"Name\" box below (for example: blender).", "Tek bir sunucu yapıştırdın. Aşağıdaki \"Ad\" kutusuna ona bir ad yaz (örneğin: blender).");
                var one = new JsonObject();
                one[nameHint] = obj.DeepClone();
                return Collect(one, result);
            }
            return Collect(obj, result);
        }

        // Not JSON: may be a plain command line (npx -y package ...)
        if (t.IndexOf('{') >= 0 || t.IndexOf('}') >= 0)
            return Loc.T("The code you pasted could not be read (", "Yapıştırdığın kod okunamadı (") + (jsonErr ?? Loc.T("unexpected format", "beklenmeyen biçim")) + Loc.T("). Copy the code from the server's install page in full and paste it again.", "). Sunucunun kurulum sayfasındaki kodu eksiksiz kopyalayıp yapıştır.");
        if (nameHint.Length == 0) return Loc.T("You pasted a plain command. Give it a name in the \"Name\" box below.", "Düz komut yapıştırdın. Aşağıdaki \"Ad\" kutusuna ona bir ad yaz.");
        var tok = Tokenize(t);
        if (tok.Count == 0) return Loc.T("The command could not be read.", "Komut okunamadı.");
        var entry = new JsonObject();
        entry["command"] = tok[0];
        var arr = new JsonArray();
        for (int i = 1; i < tok.Count; i++) arr.Add(tok[i]);
        entry["args"] = arr;
        var wrap = new JsonObject();
        wrap[nameHint] = entry;
        return Collect(wrap, result);
    }

    static string Collect(JsonObject servers, List<KeyValuePair<string, JsonObject>> result)
    {
        int n = 0;
        foreach (var kv in servers)
        {
            var name = (kv.Key ?? "").Trim();
            var e = kv.Value as JsonObject;
            if (name.Length == 0) return Loc.T("The server name cannot be empty.", "Sunucunun adı boş olamaz.");
            if (e == null) return "\"" + name + Loc.T("\" does not look like a server entry.", "\" bir sunucu ayarı gibi görünmüyor.");
            if (string.Equals(name, McpConfig.ServerName, StringComparison.OrdinalIgnoreCase))
                return "\"" + McpConfig.ServerName + Loc.T("\" is reserved for the skill bridge; use another name.", "\" adı skill köprüsüne ayrılmış; başka bir ad kullan.");
            var cmd = e["command"] == null ? "" : e["command"].ToString();
            if (string.IsNullOrWhiteSpace(cmd))
            {
                if (e["url"] != null)
                    return "\"" + name + Loc.T("\" is a remote (url-based) server. Claude's config file only supports servers that run on your computer (starting with \"command\"). Add remote servers from Claude's own Connectors section.", "\" uzak (url ile çalışan) bir sunucu. Claude'un ayar dosyası yalnızca bilgisayarda çalışan (\"command\" ile başlayan) sunucuları destekler. Uzak sunucuları Claude'un kendi Bağlayıcılar (Connectors) bölümünden ekle.");
                return "\"" + name + Loc.T("\" has no \"command\".", "\" için \"command\" bulunamadı.");
            }
            result.Add(new KeyValuePair<string, JsonObject>(name, (JsonObject)e.DeepClone()));
            n++;
        }
        return n == 0 ? Loc.T("No server was found in what you pasted.", "Yapıştırdığında hiç sunucu bulunamadı.") : null;
    }

    static List<string> Tokenize(string s)
    {
        var res = new List<string>();
        var cur = new StringBuilder();
        bool inQuote = false, has = false;
        foreach (var ch in s)
        {
            if (ch == '"') { inQuote = !inQuote; has = true; continue; }
            if (!inQuote && char.IsWhiteSpace(ch))
            {
                if (has) { res.Add(cur.ToString()); cur.Clear(); has = false; }
                continue;
            }
            cur.Append(ch);
            has = true;
        }
        if (has) res.Add(cur.ToString());
        return res;
    }

    /// <summary>Converts a server into pasteable JSON text for editing.</summary>
    public static string ToEditableJson(string name, JsonObject entry)
    {
        var inner = new JsonObject();
        inner[name] = entry.DeepClone();
        var root = new JsonObject();
        root["mcpServers"] = inner;
        return root.ToJsonString(WriteOpt);
    }

    // ---------------- Applying to config files ----------------

    /// <summary>
    /// Writes the servers in the list to a claude_desktop_config.json file (overwrites ones with the same name,
    /// leaves the others alone). Does not touch the file if nothing changed. Returns null on success.
    /// </summary>
    public static string ApplyTo(string configPath, int profile = 0)
    {
        try
        {
            var lib = Load();
            if (lib.Count == 0) return null;
            string err;
            var root = McpConfig.ReadRoot(configPath, out err);
            if (root == null) return err + Loc.T(" (file left untouched)", " (dosyaya dokunulmadı)");
            var before = root.ToJsonString();

            ApplyToRoot(lib, root, profile, null, null, null);

            if (root.ToJsonString() == before) return null;
            McpConfig.WriteRoot(configPath, root);
            return null;
        }
        catch (Exception e) { return e.Message; }
    }

    /// <summary>
    /// The pure part of ApplyTo (also used by the sync preview): puts the servers meant for this profile into root,
    /// and takes out library servers that are NOT meant for it (per-profile choice). Fills the optional lists.
    /// </summary>
    public static void ApplyToRoot(JsonObject lib, JsonObject root, int profile, List<string> added, List<string> updated, List<string> removed)
    {
        var servers = root["mcpServers"] as JsonObject;
        if (servers == null) { servers = new JsonObject(); root["mcpServers"] = servers; }
        foreach (var kv in lib)
        {
            if (kv.Key == McpConfig.ServerName) continue;
            if (Scope.McpAllowed(kv.Key, profile))
            {
                var had = servers.ContainsKey(kv.Key);
                var old = had && servers[kv.Key] != null ? servers[kv.Key].ToJsonString() : null;
                var nw = kv.Value == null ? null : kv.Value.ToJsonString();
                if (had && old == nw) continue;
                servers[kv.Key] = kv.Value == null ? null : kv.Value.DeepClone();
                if (had) { if (updated != null) updated.Add(kv.Key); }
                else if (added != null) added.Add(kv.Key);
            }
            else if (servers.ContainsKey(kv.Key))
            {
                servers.Remove(kv.Key);
                if (removed != null) removed.Add(kv.Key);
            }
        }
    }

    /// <summary>Extracts only the server with the given name from a config file.</summary>
    public static string RemoveFrom(string configPath, string name)
    {
        try
        {
            if (!File.Exists(configPath)) return null;
            string err;
            var root = McpConfig.ReadRoot(configPath, out err);
            if (root == null) return err;
            var servers = root["mcpServers"] as JsonObject;
            if (servers == null || !servers.ContainsKey(name)) return null;
            servers.Remove(name);
            McpConfig.WriteRoot(configPath, root);
            return null;
        }
        catch (Exception e) { return e.Message; }
    }

    /// <summary>Writes the list to all profiles (and to main Claude if the setting is on). Returns the list of error messages.</summary>
    public static List<string> ApplyToAll()
    {
        var errors = new List<string>();
        if (Load().Count == 0) return errors;
        foreach (var n in ProfileManager.Numbers())
        {
            var err = ApplyTo(McpConfig.ConfigOf(ProfileManager.DirOf(n)), n);
            if (err != null) errors.Add("profil" + n + ": " + err);
        }
        if (Settings.Current.McpInMain)
        {
            var main = ClaudeLocator.FindMainDataDir();
            if (main != null)
            {
                var err = ApplyTo(McpConfig.ConfigOf(main));
                if (err != null) errors.Add(Loc.T("main Claude: ", "ana Claude: ") + err);
            }
        }
        return errors;
    }

    public static List<string> RemoveFromAll(string name)
    {
        var errors = new List<string>();
        foreach (var n in ProfileManager.Numbers())
        {
            var err = RemoveFrom(McpConfig.ConfigOf(ProfileManager.DirOf(n)), name);
            if (err != null) errors.Add("profil" + n + ": " + err);
        }
        if (Settings.Current.McpInMain)
        {
            var main = ClaudeLocator.FindMainDataDir();
            if (main != null)
            {
                var err = RemoveFrom(McpConfig.ConfigOf(main), name);
                if (err != null) errors.Add(Loc.T("main Claude: ", "ana Claude: ") + err);
            }
        }
        return errors;
    }

    // ---------------- Finding from existing settings ----------------

    /// <summary>Folders to scan: main Claude's possible data folders and all profiles (label → path).</summary>
    public static List<KeyValuePair<string, string>> ScanDirs()
    {
        var dirs = new List<KeyValuePair<string, string>>();
        foreach (var c in ClaudeLocator.MainDataCandidates())
            dirs.Add(new KeyValuePair<string, string>(Loc.T("main Claude", "ana Claude"), c));
        foreach (var n in ProfileManager.Numbers())
            dirs.Add(new KeyValuePair<string, string>("profil" + n, ProfileManager.DirOf(n)));
        return dirs;
    }

    public static List<McpFound> Discover()
    {
        return Discover(ScanDirs());
    }

    /// <summary>
    /// Finds servers that are not in the list, in claude_desktop_config.json and its backups (.bak ...) in the given folders.
    /// Each name appears once: the live file first, then the newest backup.
    /// </summary>
    public static List<McpFound> Discover(IEnumerable<KeyValuePair<string, string>> dirs)
    {
        var res = new List<McpFound>();
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var k in Load()) known.Add(k.Key);

        foreach (var d in dirs)
        {
            string[] files;
            try
            {
                if (!Directory.Exists(d.Value)) continue;
                files = Directory.GetFiles(d.Value, "claude_desktop_config.json*");
            }
            catch { continue; }

            var live = Path.Combine(d.Value, "claude_desktop_config.json");
            var ordered = files
                .OrderBy(f => string.Equals(f, live, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenByDescending(f => File.GetLastWriteTimeUtc(f));
            foreach (var f in ordered)
            {
                string err;
                var root = McpConfig.ReadRoot(f, out err);
                var servers = root == null ? null : root["mcpServers"] as JsonObject;
                if (servers == null) continue;
                bool isLive = string.Equals(f, live, StringComparison.OrdinalIgnoreCase);
                foreach (var kv in servers)
                {
                    var e = kv.Value as JsonObject;
                    if (e == null || kv.Key == McpConfig.ServerName || e["command"] == null) continue;
                    if (known.Contains(kv.Key)) continue;
                    known.Add(kv.Key);
                    res.Add(new McpFound
                    {
                        Name = kv.Key,
                        Entry = (JsonObject)e.DeepClone(),
                        Source = d.Key + (isLive ? "" : Loc.T(", backup: ", ", yedek: ") + Path.GetFileName(f))
                    });
                }
            }
        }
        return res;
    }
}
