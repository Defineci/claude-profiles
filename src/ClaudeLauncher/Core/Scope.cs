using System;
using System.Collections.Generic;
using System.Linq;

namespace ClaudeLauncher.Core;

/// <summary>
/// "Which profiles get this MCP server / skill?" Off by default (everything goes everywhere). When the person turns
/// on "Choose per profile" a server or skill can be limited to some profiles. Profile 0 means main Claude, which is
/// never limited here (it has its own switches).
/// </summary>
public static class Scope
{
    public static bool Enabled { get { return Settings.Current.PerProfileChoice; } }

    static bool Allowed(Dictionary<string, List<int>> map, string key, int profile)
    {
        if (profile <= 0 || !Enabled) return true;
        List<int> list;
        if (map == null || key == null || !map.TryGetValue(key, out list) || list == null) return true;
        return list.Contains(profile);
    }

    public static bool McpAllowed(string name, int profile) { return Allowed(Settings.Current.McpProfiles, name, profile); }
    public static bool SkillAllowed(string id, int profile) { return Allowed(Settings.Current.SkillProfiles, id, profile); }

    /// <summary>The stored selection; null = all profiles. (Stored even while the switch is off.)</summary>
    public static List<int> McpSelection(string name) { return Get(Settings.Current.McpProfiles, name); }
    public static List<int> SkillSelection(string id) { return Get(Settings.Current.SkillProfiles, id); }

    static List<int> Get(Dictionary<string, List<int>> map, string key)
    {
        List<int> l;
        if (map != null && key != null && map.TryGetValue(key, out l) && l != null) return new List<int>(l);
        return null;
    }

    /// <summary>profiles == null, or covering every existing profile, means "all" (no restriction is stored).</summary>
    public static void SetMcp(string name, IEnumerable<int> profiles, IEnumerable<int> existing)
    {
        Set(Settings.Current.McpProfiles, name, profiles, existing);
    }

    public static void SetSkill(string id, IEnumerable<int> profiles, IEnumerable<int> existing)
    {
        Set(Settings.Current.SkillProfiles, id, profiles, existing);
    }

    static void Set(Dictionary<string, List<int>> map, string key, IEnumerable<int> profiles, IEnumerable<int> existing)
    {
        if (map == null || key == null) return;
        if (profiles == null) { map.Remove(key); Settings.Save(); return; }
        var sel = profiles.Distinct().OrderBy(x => x).ToList();
        var all = existing == null ? new List<int>() : existing.ToList();
        if (all.Count > 0 && all.All(sel.Contains)) map.Remove(key);
        else map[key] = sel;
        Settings.Save();
    }

    public static void ForgetMcp(string name)
    {
        if (Settings.Current.McpProfiles.Remove(name)) Settings.Save();
    }

    public static void ForgetSkill(string id)
    {
        if (Settings.Current.SkillProfiles.Remove(id)) Settings.Save();
    }

    /// <summary>Short text for a chip: "All profiles", "Profile 1, 3", "No profile".</summary>
    public static string Describe(List<int> selection)
    {
        if (selection == null) return Loc.T("All profiles", "Tüm profiller");
        if (selection.Count == 0) return Loc.T("No profile", "Hiçbir profil");
        var names = selection.OrderBy(x => x).Select(n => n.ToString());
        return (selection.Count == 1 ? Loc.T("Profile ", "Profil ") : Loc.T("Profiles ", "Profiller ")) + string.Join(", ", names);
    }
}
