using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ClaudeLauncher.Core;

/// <summary>Sync preview: says what a sync would change, without changing anything.</summary>
public static partial class SyncService
{
    public static List<string> Plan()
    {
        return Plan(ClaudeLocator.FindMainDataDir(), ProfileManager.Numbers(), ProfileManager.RunningNumbers());
    }

    static string Names(List<string> l, int max = 6)
    {
        if (l.Count <= max) return string.Join(", ", l);
        return string.Join(", ", l.Take(max)) + " +" + (l.Count - max);
    }

    static Dictionary<string, FileInfo> FilesOf(string root)
    {
        var d = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!Directory.Exists(root)) return d;
            int n = 0;
            foreach (var f in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                if (++n > 20000) break;
                d[f.Substring(root.Length).TrimStart('\\', '/')] = new FileInfo(f);
            }
        }
        catch { }
        return d;
    }

    static void DiffDir(string src, string dst, bool mirror, out int added, out int changed, out int removed)
    {
        added = changed = removed = 0;
        var s = FilesOf(src);
        var d = FilesOf(dst);
        foreach (var kv in s)
        {
            FileInfo x;
            if (!d.TryGetValue(kv.Key, out x)) added++;
            else if (mirror)
            {
                if (x.Length != kv.Value.Length || Math.Abs((x.LastWriteTimeUtc - kv.Value.LastWriteTimeUtc).TotalSeconds) > 2) changed++;
            }
            else if ((kv.Value.LastWriteTimeUtc - x.LastWriteTimeUtc).TotalSeconds > 2) changed++;   // filled-up folders: only newer files are copied
        }
        if (mirror) foreach (var k in d.Keys) if (!s.ContainsKey(k)) removed++;
    }

    static bool SameBytes(string a, string b)
    {
        try
        {
            if (!File.Exists(a) || !File.Exists(b)) return false;
            return File.ReadAllBytes(a).SequenceEqual(File.ReadAllBytes(b));
        }
        catch { return false; }
    }

    /// <summary>How many non-sensitive keys of main's config.json would change in the profile's copy.</summary>
    static int CountConfigChanges(string src, string dst)
    {
        try
        {
            var opt = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
            var s = JsonNode.Parse(File.ReadAllText(src, Encoding.UTF8), null, opt) as JsonObject;
            if (s == null) return 0;
            JsonObject d = null;
            if (File.Exists(dst))
            {
                try { d = JsonNode.Parse(File.ReadAllText(dst, Encoding.UTF8), null, opt) as JsonObject; } catch { d = null; }
            }
            int n = 0;
            foreach (var kv in s)
            {
                if (Regex.IsMatch(kv.Key, SensitiveKeys, RegexOptions.IgnoreCase)) continue;
                if (KeepsOwnChoice(kv.Key, d)) continue;
                var nw = kv.Value == null ? null : kv.Value.ToJsonString();
                string old = d != null && d.ContainsKey(kv.Key) && d[kv.Key] != null ? d[kv.Key].ToJsonString() : null;
                if (d == null || !d.ContainsKey(kv.Key) || old != nw) n++;
            }
            return n;
        }
        catch { return 0; }
    }

    /// <summary>
    /// Lines of text describing what "Sync now" would do. main may be null (main Claude not found).
    /// Nothing is written, closed or copied.
    /// </summary>
    public static List<string> Plan(string main, IEnumerable<int> profiles, ICollection<int> running)
    {
        var L = new List<string>();
        var nums = profiles == null ? new List<int>() : profiles.ToList();
        int changedProfiles = 0;

        if (main == null) L.Add(Loc.T("Main Claude data folder not found: only your MCP list and the skill bridge would be applied.", "Ana Claude veri klasörü bulunamadı: yalnızca MCP listen ve skill köprüsü uygulanır."));
        else L.Add(Loc.T("Source (main Claude): ", "Kaynak (ana Claude): ") + main);

        var open = nums.Where(n => running != null && running.Contains(n)).ToList();
        if (open.Count > 0)
            L.Add(Loc.T("Open profiles that would be closed: ", "Kapatılacak açık profiller: ") + string.Join(", ", open.Select(n => Loc.T("Profile ", "Profil ") + n))
                + (Settings.Current.ReopenAfterSync ? Loc.T(" (reopened afterwards)", " (sonra yeniden açılır)") : Loc.T(" (not reopened)", " (yeniden açılmaz)")));
        if (nums.Count == 0) L.Add(Loc.T("There are no profiles yet.", "Henüz profil yok."));

        var lib = McpLibrary.Load();

        foreach (var n in nums)
        {
            var dir = ProfileManager.DirOf(n);
            var cfg = McpConfig.ConfigOf(dir);
            var lines = new List<string>();

            // 1) Settings/MCP servers of main Claude, then the app's own MCP list on top (same order as the real sync)
            string err;
            var root = McpConfig.ReadRoot(cfg, out err);
            if (root == null)
            {
                lines.Add(Loc.T("MCP settings: the profile's config file cannot be read (", "MCP ayarları: profilin config dosyası okunamıyor (") + err + Loc.T("), it would be left untouched.", "), dokunulmaz."));
            }
            else
            {
                if (main != null && File.Exists(McpConfig.ConfigOf(main)))
                {
                    var mroot = McpConfig.ReadRoot(McpConfig.ConfigOf(main), out err);
                    if (mroot != null)
                    {
                        var add = new List<string>(); var upd = new List<string>(); var set = new List<string>();
                        MergeRoots(mroot, root, add, upd, set);
                        if (add.Count > 0) lines.Add(Loc.T("MCP servers from main Claude, added: ", "Ana Claude'dan eklenecek MCP sunucuları: ") + Names(add));
                        if (upd.Count > 0) lines.Add(Loc.T("MCP servers from main Claude, updated: ", "Ana Claude'dan güncellenecek MCP sunucuları: ") + Names(upd));
                        if (set.Count > 0) lines.Add(Loc.T("Other settings in claude_desktop_config.json that change: ", "claude_desktop_config.json içinde değişecek diğer ayarlar: ") + Names(set));
                    }
                }
                if (lib.Count > 0)
                {
                    var add = new List<string>(); var upd = new List<string>(); var rem = new List<string>();
                    McpLibrary.ApplyToRoot(lib, root, n, add, upd, rem);
                    if (add.Count > 0) lines.Add(Loc.T("Your MCP list, added: ", "MCP listenden eklenecek: ") + Names(add));
                    if (upd.Count > 0) lines.Add(Loc.T("Your MCP list, updated: ", "MCP listenden güncellenecek: ") + Names(upd));
                    if (rem.Count > 0) lines.Add(Loc.T("Removed from this profile (not meant for it): ", "Bu profilden kaldırılacak (ona ait değil): ") + Names(rem));
                }
            }

            // 2) Extensions and their settings
            if (main != null)
            {
                int a = 0, c = 0, r = 0;
                foreach (var f in SyncFiles)
                {
                    var src = Path.Combine(main, f);
                    if (!File.Exists(src)) continue;
                    var dst = Path.Combine(dir, f);
                    if (!File.Exists(dst)) a++;
                    else if (!SameBytes(src, dst)) c++;
                }
                foreach (var d in SyncDirs)
                {
                    var src = Path.Combine(main, d);
                    if (!Directory.Exists(src)) continue;
                    int da, dc, dr;
                    DiffDir(src, Path.Combine(dir, d), MirrorDir(d), out da, out dc, out dr);
                    a += da; c += dc; r += dr;
                }
                if (a + c + r > 0)
                    lines.Add(Loc.T("Extensions: ", "Uzantılar: ") + a + Loc.T(" new, ", " yeni, ") + c + Loc.T(" changed, ", " değişen, ") + r + Loc.T(" removed file(s)", " silinecek dosya"));

                foreach (var f in MergeFiles)
                {
                    var src = Path.Combine(main, f);
                    if (!File.Exists(src)) continue;
                    int k = CountConfigChanges(src, Path.Combine(dir, f));
                    if (k > 0) lines.Add(Loc.T("General settings (", "Genel ayarlar (") + f + Loc.T("): ", "): ") + k + Loc.T(" setting(s) change", " ayar değişir"));
                }
            }

            // 3) Skill bridge
            if (Settings.Current.BridgeEnabled)
            {
                var st = McpConfig.Status(cfg, n);
                if (st == "none" || st == "missing") lines.Add(Loc.T("Skill bridge: would be added", "Skill köprüsü: eklenecek"));
                else if (st == "stale") lines.Add(Loc.T("Skill bridge: would be updated (new path or profile setting)", "Skill köprüsü: güncellenecek (yeni yol ya da profil ayarı)"));
            }

            L.Add("");
            L.Add(Loc.T("Profile ", "Profil ") + n + (running != null && running.Contains(n) ? Loc.T("  (open)", "  (açık)") : ""));
            if (lines.Count == 0) L.Add("  " + Loc.T("No changes.", "Değişiklik yok."));
            else
            {
                changedProfiles++;
                foreach (var x in lines) L.Add("  - " + x);
            }
        }

        L.Add("");
        L.Add(changedProfiles == 0 && open.Count == 0
            ? Loc.T("Nothing would change. (This was only a preview; nothing was done.)", "Hiçbir şey değişmez. (Bu yalnızca önizlemeydi, hiçbir şey yapılmadı.)")
            : changedProfiles + Loc.T(" profile(s) would change. (This was only a preview; nothing was done.)", " profil değişir. (Bu yalnızca önizlemeydi, hiçbir şey yapılmadı.)"));
        return L;
    }
}
