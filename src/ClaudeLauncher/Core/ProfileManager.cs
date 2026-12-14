using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;

namespace ClaudeLauncher.Core;

public enum Dot { None, Running, Recent, Older }

public class ProfileInfo
{
    public int N;
    public string Dir;
    public string CustomName;
    public bool Running;
    public DateTime? LastClosed;
    public Dot Dot;

    public string Display
    {
        get { return string.IsNullOrWhiteSpace(CustomName) ? "Claude " + N : CustomName; }
    }
}

public static class ProfileManager
{
    class Entry { public DateTime? LastClosed; public bool WasRunning; }

    static readonly Dictionary<int, Entry> State = new Dictionary<int, Entry>();
    static readonly object Gate = new object();
    static bool _loaded;

    /// <summary>Result of the last Poll(); avoids rescanning processes on UI refreshes.</summary>
    public static HashSet<int> LastRunning = new HashSet<int>();

    public static string Root { get { return Settings.Root; } }
    public static string StateFile { get { return Path.Combine(Root, "state.json"); } }
    public static string DirOf(int n) { return Path.Combine(Root, "profil" + n); }

    public static List<int> Numbers()
    {
        var nums = new List<int>();
        try
        {
            if (Directory.Exists(Root))
            {
                foreach (var d in Directory.GetDirectories(Root))
                {
                    var m = Regex.Match(Path.GetFileName(d), @"^profil(\d+)$", RegexOptions.IgnoreCase);
                    if (m.Success) nums.Add(int.Parse(m.Groups[1].Value));
                }
            }
        }
        catch (Exception e) { Log.Write("profile list error: " + e.Message); }
        nums.Sort();
        return nums;
    }

    public static HashSet<int> RunningNumbers()
    {
        var set = new HashSet<int>();
        var root = Root;
        foreach (var p in ProcessUtil.GetClaudeProcesses())
        {
            int n = ProcessUtil.ProfileNumberFromCommandLine(p.CommandLine, root);
            if (n > 0) set.Add(n);
        }
        return set;
    }

    // ---------------- State (last close time) ----------------

    static void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        State.Clear();
        try
        {
            if (!File.Exists(StateFile)) return;
            var o = JsonNode.Parse(File.ReadAllText(StateFile)) as JsonObject;
            if (o == null) return;
            foreach (var kv in o)
            {
                int n;
                if (!int.TryParse(kv.Key, out n)) continue;
                var e = new Entry();
                var v = kv.Value as JsonObject;
                if (v != null)
                {
                    var lc = v["LastClosed"];
                    DateTime dt;
                    if (lc != null && DateTime.TryParse(lc.ToString(), null, System.Globalization.DateTimeStyles.RoundtripKind, out dt)) e.LastClosed = dt.ToLocalTime();
                    var wr = v["WasRunning"];
                    if (wr != null) { bool b; if (bool.TryParse(wr.ToString(), out b)) e.WasRunning = b; }
                }
                State[n] = e;
            }
        }
        catch (Exception e) { Log.Write("state read error: " + e.Message); }
    }

    static void SaveState()
    {
        try
        {
            Directory.CreateDirectory(Root);
            var o = new JsonObject();
            foreach (var kv in State.OrderBy(k => k.Key))
            {
                var e = new JsonObject();
                e["LastClosed"] = kv.Value.LastClosed.HasValue ? kv.Value.LastClosed.Value.ToString("o") : null;
                e["WasRunning"] = kv.Value.WasRunning;
                o[kv.Key.ToString()] = e;
            }
            File.WriteAllText(StateFile, o.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }), AppPaths.Utf8NoBom);
        }
        catch (Exception e) { Log.Write("state write error: " + e.Message); }
    }

    /// <summary>Reads the running profiles, records open→closed transitions and returns the running numbers.</summary>
    public static HashSet<int> Poll()
    {
        var running = RunningNumbers();
        lock (Gate)
        {
            EnsureLoaded();
            bool changed = false;
            var now = DateTime.Now;
            foreach (var n in Numbers())
            {
                Entry e;
                if (!State.TryGetValue(n, out e)) { e = new Entry(); State[n] = e; changed = true; }
                bool isRun = running.Contains(n);
                if (isRun && !e.WasRunning) { e.WasRunning = true; changed = true; }
                else if (!isRun && e.WasRunning) { e.WasRunning = false; e.LastClosed = now; changed = true; }
            }
            if (changed) SaveState();
            LastRunning = new HashSet<int>(running);
        }
        return running;
    }

    /// <summary>List based on the last known state, without scanning processes.</summary>
    public static List<ProfileInfo> Cached()
    {
        return Snapshot(new HashSet<int>(LastRunning));
    }

    public static Dot DotFor(DateTime? lastClosed, bool running)
    {
        if (running) return Dot.Running;
        if (lastClosed.HasValue)
        {
            double mins = (DateTime.Now - lastClosed.Value).TotalMinutes;
            if (mins < Settings.Current.RecentMinutes) return Dot.Recent;
            if (mins < Settings.Current.OlderMinutes) return Dot.Older;
        }
        return Dot.None;
    }

    public static List<ProfileInfo> Snapshot(HashSet<int> running = null)
    {
        if (running == null) running = Poll();
        var res = new List<ProfileInfo>();
        lock (Gate)
        {
            EnsureLoaded();
            foreach (var n in Numbers())
            {
                Entry e;
                State.TryGetValue(n, out e);
                var info = new ProfileInfo
                {
                    N = n,
                    Dir = DirOf(n),
                    CustomName = Settings.ProfileName(n),
                    Running = running.Contains(n),
                    LastClosed = e == null ? (DateTime?)null : e.LastClosed
                };
                info.Dot = DotFor(info.LastClosed, info.Running);
                res.Add(info);
            }
        }
        return res;
    }

    // ---------------- Operations ----------------

    /// <summary>Opens the profile (if it is already open, Claude brings its own window to the front). Returns a message on error, otherwise null.</summary>
    public static string Start(int n)
    {
        var exe = ClaudeLocator.FindExe();
        if (exe == null) return Loc.T("Claude app not found. Pick Claude.exe on the Settings page.", "Claude uygulaması bulunamadı. Ayarlar sayfasından Claude.exe dosyasını seç.");
        try
        {
            var dir = DirOf(n);
            Directory.CreateDirectory(dir);
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = "\"--user-data-dir=" + dir + "\"",
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(exe)
            };
            Process.Start(psi);
            return null;
        }
        catch (Exception e)
        {
            Log.Write(Loc.T("Could not open profile (", "Profil açılamadı (") + n + "): " + e.Message);
            return e.Message;
        }
    }

    /// <summary>Creates a new profile folder and copies main Claude's settings. Returns the new number.</summary>
    public static int Create()
    {
        int n = 1;
        while (Directory.Exists(DirOf(n))) n++;
        Directory.CreateDirectory(DirOf(n));
        var main = ClaudeLocator.FindMainDataDir();
        if (main == null) Log.Write(Loc.T("New profile: main data folder not found, settings not copied (only the skill bridge is added).", "Yeni profil: ana veri klasörü bulunamadı, ayarlar kopyalanmadı (yalnızca skill köprüsü eklenir)."));
        try { SyncService.SyncProfile(main, DirOf(n), s => Log.Write("[new profile] " + s)); }
        catch (Exception e) { Log.Write("New profile sync error: " + e.Message); }
        Log.Write("New profile created: profil" + n);
        return n;
    }

    /// <summary>
    /// Closes the given profiles. The windows are asked to close the polite way first, so that Claude can save what it keeps
    /// in memory (for example the "always allow" choices for tools); whatever is still running after a few seconds is ended.
    /// </summary>
    static void CloseProfiles(ICollection<int> numbers)
    {
        var root = Root;
        bool asked = false;
        foreach (var p in ProcessUtil.GetClaudeProcesses())
        {
            if (!numbers.Contains(ProcessUtil.ProfileNumberFromCommandLine(p.CommandLine, root))) continue;
            try
            {
                using (var pr = Process.GetProcessById(p.Pid))
                    if (pr.MainWindowHandle != IntPtr.Zero && pr.CloseMainWindow()) asked = true;
            }
            catch { }
        }
        if (asked)
        {
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < 3 && RunningNumbers().Overlaps(numbers)) Thread.Sleep(250);
        }
        foreach (var p in ProcessUtil.GetClaudeProcesses())
        {
            if (!numbers.Contains(ProcessUtil.ProfileNumberFromCommandLine(p.CommandLine, root))) continue;
            try { using (var pr = Process.GetProcessById(p.Pid)) pr.Kill(); } catch { }
        }
    }

    public static void Stop(int n)
    {
        CloseProfiles(new HashSet<int> { n });
        WaitUntilStopped(n);
        Poll();
        Log.Write("Profile terminated: profil" + n);
    }

    /// <summary>Closes all running profiles; returns the numbers of the ones that were closed.</summary>
    public static List<int> StopAll()
    {
        var running = RunningNumbers().OrderBy(x => x).ToList();
        if (running.Count > 0) CloseProfiles(new HashSet<int>(running));
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 10 && RunningNumbers().Count > 0) Thread.Sleep(300);
        Thread.Sleep(400);
        Poll();
        return running;
    }

    static void WaitUntilStopped(int n)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 10 && RunningNumbers().Contains(n)) Thread.Sleep(250);
        Thread.Sleep(300);
    }

    /// <summary>Permanently deletes the profile (confirmation must already have been obtained in the UI). Returns a message on error.</summary>
    public static string Remove(int n)
    {
        var dir = DirOf(n);
        try
        {
            Stop(n);
            // cmd rmdir: if there is a link (junction/symlink) inside, only the link is removed and the target is left untouched
            for (int i = 0; i < 5; i++)
            {
                if (!Directory.Exists(dir)) break;
                try
                {
                    var psi = new ProcessStartInfo("cmd.exe", "/c rmdir /s /q \"" + dir + "\"")
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using (var p = Process.Start(psi)) p.WaitForExit(30000);
                }
                catch { }
                if (!Directory.Exists(dir)) break;
                Thread.Sleep(600);
            }
            if (Directory.Exists(dir))
            {
                Log.Write("Profile could not be deleted: profil" + n);
                return Loc.T("The profile could not be deleted completely. A file may still be in use; close the Claude windows and try again.\n", "Profil tamamen silinemedi. Bir dosya hâlâ kullanımda olabilir; Claude pencerelerini kapatıp tekrar dene.\n") + dir;
            }
            lock (Gate) { EnsureLoaded(); State.Remove(n); SaveState(); }
            if (Settings.Current.ProfileNames.Remove(n.ToString())) Settings.Save();
            Log.Write("Profile deleted: profil" + n);
            return null;
        }
        catch (Exception e)
        {
            Log.Write("Profile delete error: " + e.Message);
            return e.Message;
        }
    }

    public static void SetName(int n, string name)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) Settings.Current.ProfileNames.Remove(n.ToString());
        else Settings.Current.ProfileNames[n.ToString()] = name;
        Settings.Save();
    }
}
