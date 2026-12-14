using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;

namespace ClaudeLauncher.Core;

public class SyncResult
{
    public bool Ok;
    public string Message = "";
    public int Profiles;
    public List<string> Lines = new List<string>();
}

public class BridgeStatus
{
    public int Total;          // number of profiles
    public int Connected;      // number of profiles with a correct bridge
    public int Stale;          // bridge present but the app path is outdated
    public string Main = "none";   // main Claude: ok / stale / none / missing / error / nodir
}

/// <summary>
/// Applies main Claude's settings to the profiles and connects the skill bridge (MCP) to the profiles.
/// Session/account files are deliberately not copied.
/// </summary>
public static partial class SyncService
{
    // claude_desktop_config.json is NOT in this list: it is not overwritten, it is merged via MergeDesktopConfig.
    static readonly string[] SyncFiles = { "extensions-installations.json", "extensions-blocklist.json" };
    static readonly string[] SyncDirs = { "Claude Extensions", "Claude Extensions Settings" };
    static readonly string[] MergeFiles = { "config.json" };
    // Only "Claude Extensions" (the extension files themselves) is mirrored. "Claude Extensions Settings" holds choices the user made
    // in that profile, so it is only filled up: nothing is deleted there and newer files in the profile are not replaced.
    static bool MirrorDir(string name) { return name == "Claude Extensions"; }

    // Settings that look like the user's own permission choices ("always allow" and the like): once a profile has such a key, it keeps its own value.
    const string OwnChoiceKeys = "permission|allow|approv|consent|trust";

    static bool KeepsOwnChoice(string key, JsonObject dst)
    {
        return dst != null && dst.ContainsKey(key) && Regex.IsMatch(key, OwnChoiceKeys, RegexOptions.IgnoreCase);
    }

    const string SensitiveKeys = "oauth|token|credential|secret|session|cookie|account|organization|orgid|userid|user_id|deviceid|device_id|installid|install_id|statsig|sentry|email|uuid|anonymous|ant-did";

    static bool IsLink(string path)
    {
        try
        {
            FileSystemInfo i = Directory.Exists(path) ? (FileSystemInfo)new DirectoryInfo(path) : new FileInfo(path);
            return i.Exists && (i.Attributes & FileAttributes.ReparsePoint) != 0;
        }
        catch { return false; }
    }

    static bool Robocopy(string src, string dst, bool mirror)
    {
        var args = "\"" + src + "\" \"" + dst + "\" " + (mirror ? "/MIR" : "/E /XO") + " /R:1 /W:1 /NFL /NDL /NJH /NJS /NP";
        var psi = new ProcessStartInfo("robocopy.exe", args) { UseShellExecute = false, CreateNoWindow = true };
        using (var p = Process.Start(psi))
        {
            p.WaitForExit(120000);
            return p.ExitCode < 8;
        }
    }

    /// <summary>Merges the settings in the main folder key by key; skips account/session keys.</summary>
    public static void MergeConfig(string src, string dst)
    {
        if (IsLink(dst)) return;
        var opt = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        var s = JsonNode.Parse(File.ReadAllText(src, Encoding.UTF8), null, opt) as JsonObject;
        if (s == null) return;
        JsonObject d = null;
        if (File.Exists(dst))
        {
            try { d = JsonNode.Parse(File.ReadAllText(dst, Encoding.UTF8), null, opt) as JsonObject; } catch { d = null; }
            File.Copy(dst, dst + ".bak", true);
        }
        if (d == null) d = new JsonObject();
        foreach (var kv in s)
        {
            if (Regex.IsMatch(kv.Key, SensitiveKeys, RegexOptions.IgnoreCase)) continue;
            if (KeepsOwnChoice(kv.Key, d)) continue;
            d[kv.Key] = kv.Value == null ? null : kv.Value.DeepClone();
        }
        File.WriteAllText(dst, d.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), AppPaths.Utf8NoBom);
    }

    /// <summary>
    /// The pure part of MergeDesktopConfig (also used by the sync preview): copies main's settings and MCP servers
    /// into d, keeps d's own servers. The optional lists receive what was added / updated.
    /// </summary>
    internal static void MergeRoots(JsonObject s, JsonObject d, List<string> addedServers, List<string> updatedServers, List<string> changedSettings)
    {
        foreach (var kv in s)
        {
            if (kv.Key == "mcpServers")
            {
                var sm = kv.Value as JsonObject;
                if (sm == null) continue;
                var dm = d["mcpServers"] as JsonObject;
                if (dm == null) { dm = new JsonObject(); d["mcpServers"] = dm; }
                foreach (var sv in sm)
                {
                    if (sv.Key == McpConfig.ServerName) continue;
                    bool had = dm.ContainsKey(sv.Key);
                    var old = had && dm[sv.Key] != null ? dm[sv.Key].ToJsonString() : null;
                    var nw = sv.Value == null ? null : sv.Value.ToJsonString();
                    if (had && old == nw) continue;
                    dm[sv.Key] = sv.Value == null ? null : sv.Value.DeepClone();
                    if (had) { if (updatedServers != null) updatedServers.Add(sv.Key); }
                    else if (addedServers != null) addedServers.Add(sv.Key);
                }
            }
            else
            {
                if (KeepsOwnChoice(kv.Key, d)) continue;
                bool had = d.ContainsKey(kv.Key);
                var old = had && d[kv.Key] != null ? d[kv.Key].ToJsonString() : null;
                var nw = kv.Value == null ? null : kv.Value.ToJsonString();
                if (had && old == nw) continue;
                d[kv.Key] = kv.Value == null ? null : kv.Value.DeepClone();
                if (changedSettings != null) changedSettings.Add(kv.Key);
            }
        }
    }

    /// <summary>
    /// claude_desktop_config.json: adds/updates the main file's settings and MCP servers in the profile,
    /// does NOT delete the profile's own MCP servers. Returns null on success, otherwise an error message.
    /// </summary>
    public static string MergeDesktopConfig(string src, string dst)
    {
        try
        {
            if (IsLink(dst)) return null;
            string err;
            var s = McpConfig.ReadRoot(src, out err);
            if (s == null) return Loc.T("could not read main config: ", "ana config okunamadı: ") + err;
            var d = McpConfig.ReadRoot(dst, out err);
            if (d == null) return Loc.T("could not read profile config: ", "profil config okunamadı: ") + err + Loc.T(" (file left untouched)", " (dosyaya dokunulmadı)");
            var before = d.ToJsonString();

            MergeRoots(s, d, null, null, null);

            if (d.ToJsonString() == before) return null;
            McpConfig.WriteRoot(dst, d);
            return null;
        }
        catch (Exception e) { return e.Message; }
    }

    /// <summary>"...\profil3" -> 3; 0 when the folder name does not look like a profile.</summary>
    public static int ProfileNumberOf(string dir)
    {
        try
        {
            var m = Regex.Match(Path.GetFileName((dir ?? "").TrimEnd('\\', '/')), @"^profil(\d+)$", RegexOptions.IgnoreCase);
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }
        catch { return 0; }
    }

    /// <summary>Updates a single profile. If main is null, only the MCP list and the skill bridge are applied.</summary>
    public static void SyncProfile(string main, string dir, Action<string> log)
    {
        Directory.CreateDirectory(dir);
        int profile = ProfileNumberOf(dir);

        if (main != null)
        {
            foreach (var f in SyncFiles)
            {
                var src = Path.Combine(main, f);
                var dst = Path.Combine(dir, f);
                if (!File.Exists(src)) continue;
                if (IsLink(dst)) { if (log != null) log(Loc.T("skipped (link): ", "atlandı (bağlantı): ") + f); continue; }
                try
                {
                    if (File.Exists(dst)) File.Copy(dst, dst + ".bak", true);
                    File.Copy(src, dst, true);
                }
                catch (Exception e) { if (log != null) log(Loc.T("copy error (", "kopyalama hatası (") + f + "): " + e.Message); }
            }

            foreach (var d in SyncDirs)
            {
                var src = Path.Combine(main, d);
                var dst = Path.Combine(dir, d);
                if (!Directory.Exists(src)) continue;
                if (IsLink(dst)) { if (log != null) log(Loc.T("skipped (link): ", "atlandı (bağlantı): ") + d); continue; }
                try
                {
                    if (!Robocopy(src, dst, MirrorDir(d)) && log != null) log(Loc.T("robocopy error: ", "robocopy hatası: ") + d);
                }
                catch (Exception e) { if (log != null) log(Loc.T("folder copy error (", "klasör kopyalama hatası (") + d + "): " + e.Message); }
            }

            foreach (var f in MergeFiles)
            {
                var src = Path.Combine(main, f);
                if (!File.Exists(src)) continue;
                try { MergeConfig(src, Path.Combine(dir, f)); }
                catch (Exception e) { if (log != null) log(Loc.T("config merge error: ", "config birleştirme hatası: ") + e.Message); }
            }

            var mainCfg = McpConfig.ConfigOf(main);
            if (File.Exists(mainCfg))
            {
                var merr = MergeDesktopConfig(mainCfg, McpConfig.ConfigOf(dir));
                if (log != null) log(merr == null ? Loc.T("MCP settings merged (profile-specific servers kept).", "MCP ayarları birleştirildi (profile özel sunucular korundu).") : Loc.T("MCP settings could not be merged: ", "MCP ayarları birleştirilemedi: ") + merr);
            }
        }

        // The app's own MCP list (MCP servers page): written to every profile
        var lerr = McpLibrary.ApplyTo(McpConfig.ConfigOf(dir), profile);
        if (lerr != null && log != null) log(Loc.T("could not write MCP list (", "MCP listesi yazılamadı (") + Path.GetFileName(dir) + "): " + lerr);

        if (Settings.Current.BridgeEnabled)
        {
            var err = McpConfig.EnsureBridge(McpConfig.ConfigOf(dir), profile);
            if (err != null && log != null) log(Loc.T("could not add skill bridge (", "skill köprüsü eklenemedi (") + Path.GetFileName(dir) + "): " + err);
        }
    }

    /// <summary>Does everything: closes open profiles, updates each profile, reopens them if asked.</summary>
    public static SyncResult RunAll(Action<string> progress)
    {
        var res = new SyncResult();
        Action<string> log = s =>
        {
            res.Lines.Add(s);
            Log.Write("[sync] " + s);
            if (progress != null) progress(s);
        };

        try
        {
            var main = ClaudeLocator.FindMainDataDir();
            if (main == null) log(Loc.T("Main Claude data folder not found: settings will not be copied, only the skill bridge will be applied.", "Ana Claude veri klasörü bulunamadı: ayarlar kopyalanmayacak, yalnızca skill köprüsü uygulanacak."));
            else log(Loc.T("Source (main Claude): ", "Kaynak (ana Claude): ") + main);

            var reopen = new List<int>();
            if (ProfileManager.RunningNumbers().Count > 0)
            {
                log(Loc.T("Closing open profiles...", "Açık profiller kapatılıyor..."));
                reopen = ProfileManager.StopAll();
            }

            foreach (var n in ProfileManager.Numbers())
            {
                log(Loc.T("Profile ", "Profil ") + n + Loc.T(" updating...", " güncelleniyor..."));
                SyncProfile(main, ProfileManager.DirOf(n), log);
                res.Profiles++;
            }

            if (Settings.Current.BridgeEnabled && Settings.Current.BridgeInMain && main != null)
            {
                var err = McpConfig.EnsureBridge(McpConfig.ConfigOf(main));
                log(err == null ? Loc.T("Skill bridge connected to main Claude.", "Ana Claude'a skill köprüsü bağlandı.") : Loc.T("Could not add the bridge to main Claude: ", "Ana Claude'a köprü eklenemedi: ") + err);
            }

            if (Settings.Current.McpInMain && main != null)
            {
                var merr = McpLibrary.ApplyTo(McpConfig.ConfigOf(main));
                log(merr == null ? Loc.T("MCP list also applied to main Claude.", "MCP listesi ana Claude'a da uygulandı.") : Loc.T("Could not write the MCP list to main Claude: ", "MCP listesi ana Claude'a yazılamadı: ") + merr);
            }

            if (Settings.Current.ReopenAfterSync)
            {
                foreach (var n in reopen)
                {
                    var err = ProfileManager.Start(n);
                    log(err == null ? Loc.T("Profile ", "Profil ") + n + Loc.T(" reopened.", " yeniden açıldı.") : Loc.T("Profile ", "Profil ") + n + Loc.T(" could not be opened: ", " açılamadı: ") + err);
                    Thread.Sleep(500);
                }
            }

            res.Ok = true;
            res.Message = res.Profiles + Loc.T(" profile(s) updated.", " profil güncellendi.");
            log(Loc.T("Done: ", "Bitti: ") + res.Message);
        }
        catch (Exception e)
        {
            res.Ok = false;
            res.Message = e.Message;
            log(Loc.T("ERROR: ", "HATA: ") + e.Message);
        }
        return res;
    }

    // ---------------- Skill bridge: bulk connect / remove / status ----------------

    public static List<string> ApplyBridgeToAll(Action<string> log)
    {
        var errors = new List<string>();
        foreach (var n in ProfileManager.Numbers())
        {
            var err = McpConfig.EnsureBridge(McpConfig.ConfigOf(ProfileManager.DirOf(n)), n);
            if (err != null) { errors.Add("profil" + n + ": " + err); if (log != null) log("profil" + n + ": " + err); }
        }
        if (Settings.Current.BridgeInMain)
        {
            var main = ClaudeLocator.FindMainDataDir();
            if (main != null)
            {
                var err = McpConfig.EnsureBridge(McpConfig.ConfigOf(main));
                if (err != null) errors.Add(Loc.T("main Claude: ", "ana Claude: ") + err);
            }
        }
        return errors;
    }

    public static List<string> RemoveBridgeFromAll()
    {
        var errors = new List<string>();
        foreach (var n in ProfileManager.Numbers())
        {
            var err = McpConfig.RemoveBridge(McpConfig.ConfigOf(ProfileManager.DirOf(n)));
            if (err != null) errors.Add("profil" + n + ": " + err);
        }
        var main = ClaudeLocator.FindMainDataDir();
        if (main != null)
        {
            var err = McpConfig.RemoveBridge(McpConfig.ConfigOf(main));
            if (err != null) errors.Add(Loc.T("main Claude: ", "ana Claude: ") + err);
        }
        return errors;
    }

    public static BridgeStatus GetBridgeStatus()
    {
        var st = new BridgeStatus();
        foreach (var n in ProfileManager.Numbers())
        {
            st.Total++;
            var s = McpConfig.Status(McpConfig.ConfigOf(ProfileManager.DirOf(n)), n);
            if (s == "ok") st.Connected++;
            else if (s == "stale") st.Stale++;
        }
        var main = ClaudeLocator.FindMainDataDir();
        st.Main = main == null ? "nodir" : McpConfig.Status(McpConfig.ConfigOf(main));
        return st;
    }
}
