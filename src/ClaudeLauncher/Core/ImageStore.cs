using System;
using System.IO;
using System.Text;

namespace ClaudeLauncher.Core;

/// <summary>
/// Where the pictures people attach to profiles, skills and MCP servers live: one small PNG per item in
/// %LOCALAPPDATA%\ClaudeLauncher\images. The file name is built from the kind and the id, so no settings are needed.
/// </summary>
public static class ImageStore
{
    public const string Profile = "profile";
    public const string Skill = "skill";
    public const string Mcp = "mcp";

    const int MaxName = 100;

    public static string Dir { get { return Path.Combine(AppPaths.DataDir, "images"); } }

    /// <summary>
    /// A file-name-safe form of an id. Letters, digits, '-' and '_' stay; everything else becomes "~" + 4 hex digits,
    /// so two different ids never end up with the same name and nothing like ".." or "\" can get through.
    /// </summary>
    public static string Sanitize(string id)
    {
        var sb = new StringBuilder();
        foreach (var c in id ?? "")
        {
            if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_') sb.Append(c);
            else sb.Append('~').Append(((int)c).ToString("x4"));
        }
        if (sb.Length <= MaxName) return sb.ToString();
        // Very long ids: keep the start and add a stable hash of the whole id (string.GetHashCode is not stable between runs).
        uint h = 2166136261;
        foreach (var c in id) { h ^= c; h *= 16777619; }
        return sb.ToString(0, 80) + "~~" + h.ToString("x8");
    }

    public static string FileName(string kind, string id)
    {
        return Sanitize(kind) + "-" + Sanitize(id) + ".png";
    }

    public static string PathFor(string kind, string id)
    {
        return Path.Combine(Dir, FileName(kind, id));
    }

    public static bool Has(string kind, string id)
    {
        try { return File.Exists(PathFor(kind, id)); }
        catch { return false; }
    }

    /// <summary>Changes whenever the picture changes (0 = no picture); used to know when a cached copy is stale.</summary>
    public static long Stamp(string kind, string id)
    {
        try
        {
            var f = PathFor(kind, id);
            if (!File.Exists(f)) return 0;
            var fi = new FileInfo(f);
            return fi.LastWriteTimeUtc.Ticks ^ (fi.Length << 40);
        }
        catch { return 0; }
    }

    /// <summary>Stores the PNG bytes as the picture of the item. Returns false if it could not be written.</summary>
    public static bool Save(string kind, string id, byte[] png)
    {
        if (png == null || png.Length == 0) return false;
        try
        {
            Directory.CreateDirectory(Dir);
            var f = PathFor(kind, id);
            var tmp = f + ".tmp";
            File.WriteAllBytes(tmp, png);
            File.Move(tmp, f, true);
            return true;
        }
        catch (Exception e)
        {
            Log.Write("image save error: " + e.Message);
            return false;
        }
    }

    /// <summary>Removes the picture of the item (nothing happens if it has none).</summary>
    public static void Delete(string kind, string id)
    {
        try
        {
            var f = PathFor(kind, id);
            if (File.Exists(f)) File.Delete(f);
        }
        catch (Exception e) { Log.Write("image delete error: " + e.Message); }
    }
}
