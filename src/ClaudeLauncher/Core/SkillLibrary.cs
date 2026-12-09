using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ClaudeLauncher.Core;

public class SkillInfo
{
    public string Id;            // folder name
    public string Name;          // name from SKILL.md (folder name if absent)
    public string Description;
    public string Dir;
    public long Bytes;
    public int FileCount;
    public bool Enabled;
}

/// <summary>
/// Skill library shared by all profiles: &lt;profile folder&gt;\skills\&lt;skill-name&gt;\SKILL.md
/// The bridge (MCP) reads this folder; additions/removals take effect immediately.
/// </summary>
public static class SkillLibrary
{
    public static string Dir { get { return Path.Combine(Settings.Root, "skills"); } }

    public static void EnsureDir()
    {
        try { Directory.CreateDirectory(Dir); } catch { }
    }

    // ---------------- Listing ----------------

    public static List<SkillInfo> List()
    {
        var res = new List<SkillInfo>();
        var d = Dir;
        if (!Directory.Exists(d)) return res;
        string[] subs;
        try { subs = Directory.GetDirectories(d); } catch { return res; }
        foreach (var sub in subs.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            var id = Path.GetFileName(sub);
            if (id.StartsWith("_") || id.StartsWith(".")) continue;
            var md = Path.Combine(sub, "SKILL.md");
            if (!File.Exists(md)) continue;

            string name, desc;
            try { ParseFrontmatter(File.ReadAllText(md, Encoding.UTF8), out name, out desc); }
            catch { name = null; desc = null; }

            var info = new SkillInfo
            {
                Id = id,
                Name = string.IsNullOrWhiteSpace(name) ? id : name.Trim(),
                Description = (desc ?? "").Trim(),
                Dir = sub,
                Enabled = Settings.IsSkillEnabled(id)
            };
            try
            {
                foreach (var f in Directory.EnumerateFiles(sub, "*", SearchOption.AllDirectories))
                {
                    info.FileCount++;
                    info.Bytes += new FileInfo(f).Length;
                }
            }
            catch { }
            res.Add(info);
        }
        return res;
    }

    /// <summary>The skills a given profile may use: enabled, and (when "Choose per profile" is on) meant for that profile.</summary>
    public static List<SkillInfo> ListFor(int profile)
    {
        var res = new List<SkillInfo>();
        foreach (var s in List())
            if (s.Enabled && Scope.SkillAllowed(s.Id, profile)) res.Add(s);
        return res;
    }

    public static SkillInfo Find(string nameOrId)
    {
        if (string.IsNullOrWhiteSpace(nameOrId)) return null;
        var all = List();
        return all.FirstOrDefault(s => string.Equals(s.Id, nameOrId, StringComparison.OrdinalIgnoreCase))
            ?? all.FirstOrDefault(s => string.Equals(s.Name, nameOrId, StringComparison.OrdinalIgnoreCase));
    }

    // ---------------- SKILL.md header (YAML frontmatter) ----------------

    public static void ParseFrontmatter(string text, out string name, out string description)
    {
        name = null;
        description = null;
        if (text == null) return;
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        int i = 0;
        if (lines.Length > 0 && lines[0].Length > 0 && lines[0][0] == '﻿') lines[0] = lines[0].Substring(1);
        if (lines.Length == 0 || lines[0].Trim() != "---") return;
        i = 1;
        while (i < lines.Length && lines[i].Trim() != "---")
        {
            var line = lines[i];
            var m = Regex.Match(line, @"^(name|description)\s*:\s*(.*)$");
            if (!m.Success) { i++; continue; }
            string key = m.Groups[1].Value;
            string val = m.Groups[2].Value.Trim();
            i++;

            bool block = Regex.IsMatch(val, @"^[>|][+-]?$");
            var sb = new StringBuilder();
            if (!block && val.Length > 0) sb.Append(val);
            // Indented continuation lines (block or multi-line plain text)
            while (i < lines.Length && lines[i].Trim() != "---" && (lines[i].Length == 0 || char.IsWhiteSpace(lines[i][0])))
            {
                var t = lines[i].Trim();
                if (t.Length > 0)
                {
                    if (sb.Length > 0) sb.Append(' ');
                    sb.Append(t);
                }
                i++;
            }
            var v = sb.ToString().Trim();
            if (v.Length >= 2 && ((v[0] == '"' && v[v.Length - 1] == '"') || (v[0] == '\'' && v[v.Length - 1] == '\'')))
                v = v.Substring(1, v.Length - 2);
            if (key == "name") name = v; else description = v;
        }
    }

    // ---------------- Adding ----------------

    /// <summary>Adds a zip file to the library. Returns null on success, otherwise an error message.</summary>
    public static string AddZip(string zipPath, List<string> added)
    {
        EnsureDir();
        var tmp = Path.Combine(Path.GetTempPath(), "claude-skill-" + Guid.NewGuid().ToString("N"));
        try
        {
            ZipFile.ExtractToDirectory(zipPath, tmp);
            var names = ImportTree(tmp, Path.GetFileNameWithoutExtension(zipPath));
            if (names.Count == 0) return Loc.T("No SKILL.md found in the zip: ", "Zip içinde SKILL.md bulunamadı: ") + Path.GetFileName(zipPath);
            if (added != null) added.AddRange(names);
            Log.Write("Skill added (zip " + Path.GetFileName(zipPath) + "): " + string.Join(", ", names));
            return null;
        }
        catch (Exception e)
        {
            Log.Write("Skill zip error (" + zipPath + "): " + e.Message);
            return Loc.T("Could not open the zip: ", "Zip açılamadı: ") + e.Message;
        }
        finally { try { Directory.Delete(tmp, true); } catch { } }
    }

    /// <summary>Adds a folder (one containing SKILL.md, or a parent folder that holds such folders) to the library.</summary>
    public static string AddFolder(string folder, List<string> added)
    {
        EnsureDir();
        try
        {
            var names = ImportTree(folder, Path.GetFileName(folder.TrimEnd('\\', '/')));
            if (names.Count == 0) return Loc.T("No SKILL.md found in the folder.", "Klasörde SKILL.md bulunamadı.");
            if (added != null) added.AddRange(names);
            Log.Write("Skill added (folder " + folder + "): " + string.Join(", ", names));
            return null;
        }
        catch (Exception e)
        {
            Log.Write("Skill folder error: " + e.Message);
            return e.Message;
        }
    }

    /// <summary>Imports zips dropped directly into the library folder and moves them to the _zips folder.</summary>
    public static int ImportPendingZips()
    {
        int count = 0;
        try
        {
            var d = Dir;
            if (!Directory.Exists(d)) return 0;
            foreach (var z in Directory.GetFiles(d, "*.zip"))
            {
                var err = AddZip(z, null);
                if (err != null) continue;
                var arch = Path.Combine(d, "_zips");
                Directory.CreateDirectory(arch);
                var dst = Path.Combine(arch, Path.GetFileName(z));
                if (File.Exists(dst)) dst = Path.Combine(arch, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Path.GetFileName(z));
                try { File.Move(z, dst); } catch { }
                count++;
            }
        }
        catch (Exception e) { Log.Write("Pending zip import error: " + e.Message); }
        return count;
    }

    static List<string> ImportTree(string root, string fallbackName)
    {
        var names = new List<string>();
        foreach (var dir in FindSkillDirs(root, 3))
        {
            bool isRoot = string.Equals(Path.GetFullPath(dir).TrimEnd('\\', '/'), Path.GetFullPath(root).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
            var name = Sanitize(isRoot ? fallbackName : Path.GetFileName(dir));
            if (name.Length == 0) name = "skill";
            var dst = Path.Combine(Dir, name);
            if (Directory.Exists(dst)) Directory.Delete(dst, true);
            CopyDirectory(dir, dst);
            names.Add(name);
        }
        return names;
    }

    /// <summary>Finds folders containing SKILL.md; does not descend into a folder once it is found.</summary>
    public static List<string> FindSkillDirs(string root, int maxDepth)
    {
        var found = new List<string>();
        var level = new List<string> { root };
        for (int depth = 0; depth <= maxDepth && level.Count > 0; depth++)
        {
            var next = new List<string>();
            foreach (var p in level)
            {
                if (File.Exists(Path.Combine(p, "SKILL.md"))) { found.Add(p); continue; }
                try
                {
                    foreach (var c in Directory.GetDirectories(p))
                    {
                        var n = Path.GetFileName(c);
                        if (n == "node_modules" || n == ".git" || n == "__MACOSX") continue;
                        next.Add(c);
                    }
                }
                catch { }
            }
            level = next;
        }
        return found;
    }

    /// <summary>Searches main Claude's data folder (and its subfolders) for leftover SKILL.md folders.</summary>
    public static List<string> ScanMainForSkills()
    {
        var res = new List<string>();
        foreach (var b in ClaudeLocator.MainDataCandidates())
        {
            var lam = Path.Combine(b, "local-agent-mode-sessions");
            if (!Directory.Exists(lam)) continue;
            var level = new List<string> { lam };
            for (int depth = 0; depth <= 7 && level.Count > 0; depth++)
            {
                var next = new List<string>();
                foreach (var p in level)
                {
                    if (File.Exists(Path.Combine(p, "SKILL.md"))) { res.Add(p); continue; }
                    try
                    {
                        foreach (var c in Directory.GetDirectories(p))
                        {
                            var n = Path.GetFileName(c);
                            if (Regex.IsMatch(n, "^(local_|agent$|vm_bundles|node_modules)")) continue;
                            next.Add(c);
                        }
                    }
                    catch { }
                }
                level = next;
            }
        }
        return res.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static string ImportFoundFolders(IEnumerable<string> dirs, List<string> added)
    {
        EnsureDir();
        try
        {
            foreach (var d in dirs)
            {
                var name = Sanitize(Path.GetFileName(d));
                var dst = Path.Combine(Dir, name);
                if (Directory.Exists(dst)) continue;       // leave existing ones alone
                CopyDirectory(d, dst);
                if (added != null) added.Add(name);
            }
            return null;
        }
        catch (Exception e) { return e.Message; }
    }

    // ---------------- Deleting / enabling-disabling ----------------

    public static void Remove(string id)
    {
        try
        {
            var dir = Path.Combine(Dir, id);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Settings.Current.DisabledSkills.RemoveAll(x => string.Equals(x, id, StringComparison.OrdinalIgnoreCase));
            Settings.Save();
            Scope.ForgetSkill(id);
            Log.Write("Skill deleted: " + id);
        }
        catch (Exception e) { Log.Write("Skill delete error: " + e.Message); }
    }

    public static void SetEnabled(string id, bool on)
    {
        var list = Settings.Current.DisabledSkills;
        list.RemoveAll(x => string.Equals(x, id, StringComparison.OrdinalIgnoreCase));
        if (!on) list.Add(id);
        Settings.Save();
    }

    // ---------------- Helpers ----------------

    static string Sanitize(string name)
    {
        if (name == null) return "";
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '-');
        return name.Trim().Trim('.');
    }

    public static void CopyDirectory(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (var f in Directory.GetFiles(src))
            File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
        foreach (var d in Directory.GetDirectories(src))
        {
            var n = Path.GetFileName(d);
            if (n == ".git" || n == "node_modules" || n == "__MACOSX") continue;
            CopyDirectory(d, Path.Combine(dst, n));
        }
    }

    public static string FormatSize(long b)
    {
        if (b < 1024) return b + " B";
        if (b < 1024 * 1024) return (b / 1024.0).ToString("0.#") + " KB";
        return (b / 1024.0 / 1024.0).ToString("0.#") + " MB";
    }
}
