using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;

namespace ClaudeLauncher.Core;

/// <summary>
/// Minimal MCP server (stdio, one JSON-RPC message per line).
/// Exposes the skill library to Claude as tools: list_skills, read_skill, read_skill_file.
/// In this mode only protocol messages are written to stdout; everything else is logged to a file.
/// </summary>
public static class McpBridge
{
    static readonly string[] Supported = { "2024-11-05", "2025-03-26", "2025-06-18", "2025-11-25" };
    const int MaxFileBytes = 400 * 1024;

    static readonly object OutLock = new object();
    static Stream _out;

    // The profile this bridge instance serves (0 = main Claude / unknown): decides which skills it offers.
    internal static int _profile;

    /// <summary>The skills this bridge may offer. Settings are re-read so changes made in the app apply without a restart.</summary>
    static List<SkillInfo> Visible()
    {
        try { Settings.Reload(); } catch { }
        return SkillLibrary.ListFor(_profile);
    }

    public static int Run(int profile = 0)
    {
        _profile = profile;
        Log.Write("[mcp] bridge started (profile " + profile + ")");
        try { Settings.Reload(); SkillLibrary.ImportPendingZips(); } catch { }

        var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
        var output = Console.OpenStandardOutput();
        _out = output;
        FileSystemWatcher watcher = StartWatcher();
        string line;
        while ((line = input.ReadLine()) != null)
        {
            if (line.Trim().Length == 0) continue;
            JsonNode node;
            try { node = JsonNode.Parse(line); } catch { continue; }
            try
            {
                var arr = node as JsonArray;
                if (arr != null)
                {
                    foreach (var item in arr)
                    {
                        var r = Handle(item as JsonObject);
                        if (r != null) Send(output, r);
                    }
                }
                else
                {
                    var r = Handle(node as JsonObject);
                    if (r != null) Send(output, r);
                }
            }
            catch (Exception e) { Log.Write("[mcp] handling error: " + e.Message); }
        }
        try { if (watcher != null) watcher.Dispose(); } catch { }
        Log.Write("[mcp] bridge closed");
        return 0;
    }

    static void Send(Stream output, JsonObject resp)
    {
        var bytes = new UTF8Encoding(false).GetBytes(resp.ToJsonString() + "\n");
        lock (OutLock)
        {
            output.Write(bytes, 0, bytes.Length);
            output.Flush();
        }
    }

    // ---------------- Notify the client when the library changes ----------------

    static DateTime _lastNotify = DateTime.MinValue;

    /// <summary>Sends a notification when the skills folder changes so the tool list gets refreshed (at most once per second).</summary>
    static FileSystemWatcher StartWatcher()
    {
        try
        {
            var dir = SkillLibrary.Dir;
            Directory.CreateDirectory(dir);
            var w = new FileSystemWatcher(dir) { IncludeSubdirectories = true, EnableRaisingEvents = false };
            FileSystemEventHandler h = (s, e) => NotifyListChanged();
            w.Created += h;
            w.Deleted += h;
            w.Changed += h;
            w.Renamed += (s, e) => NotifyListChanged();
            w.EnableRaisingEvents = true;
            return w;
        }
        catch (Exception e)
        {
            Log.Write("[mcp] could not start watcher: " + e.Message);
            return null;
        }
    }

    static void NotifyListChanged()
    {
        try
        {
            lock (OutLock)
            {
                if ((DateTime.Now - _lastNotify).TotalMilliseconds < 1000) return;
                _lastNotify = DateTime.Now;
            }
            var n = new JsonObject();
            n["jsonrpc"] = "2.0";
            n["method"] = "notifications/tools/list_changed";
            if (_out != null) Send(_out, n);
        }
        catch { }
    }

    /// <summary>Handles a single JSON-RPC message. Returns null when no response is needed (notification).</summary>
    public static JsonObject Handle(JsonObject msg)
    {
        if (msg == null) return null;
        var method = msg["method"] == null ? null : msg["method"].ToString();
        var id = msg["id"];
        if (method == null) return null;          // response coming from the client, ignore

        JsonNode result = null;
        JsonObject error = null;
        var p = msg["params"] as JsonObject;
        switch (method)
        {
            case "initialize": result = Initialize(p); break;
            case "ping": result = new JsonObject(); break;
            case "tools/list": result = ToolsList(); break;
            case "tools/call": result = ToolsCall(p); break;
            case "resources/list": result = new JsonObject { ["resources"] = new JsonArray() }; break;
            case "resources/templates/list": result = new JsonObject { ["resourceTemplates"] = new JsonArray() }; break;
            case "prompts/list": result = new JsonObject { ["prompts"] = new JsonArray() }; break;
            default:
                if (method.StartsWith("notifications/")) return null;
                error = new JsonObject { ["code"] = -32601, ["message"] = "Method not found: " + method };
                break;
        }
        if (id == null) return null;               // notification
        var resp = new JsonObject();
        resp["jsonrpc"] = "2.0";
        resp["id"] = id.DeepClone();
        if (error != null) resp["error"] = error; else resp["result"] = result;
        return resp;
    }

    // ---------------- initialize ----------------

    static JsonNode Initialize(JsonObject p)
    {
        string req = (p != null && p["protocolVersion"] != null) ? p["protocolVersion"].ToString() : null;
        string ver = (req != null && Supported.Contains(req)) ? req : "2025-06-18";
        var res = new JsonObject();
        res["protocolVersion"] = ver;
        res["capabilities"] = new JsonObject { ["tools"] = new JsonObject { ["listChanged"] = true } };
        res["serverInfo"] = new JsonObject { ["name"] = McpConfig.ServerName, ["version"] = AppPaths.Version };
        res["instructions"] = BuildInstructions();
        return res;
    }

    static string Short(string s, int max)
    {
        if (s == null) return "";
        s = s.Replace("\r", " ").Replace("\n", " ").Trim();
        return s.Length <= max ? s : s.Substring(0, max - 1) + "…";
    }

    public static string BuildInstructions()
    {
        List<SkillInfo> skills;
        try { skills = Visible(); }
        catch { skills = new List<SkillInfo>(); }

        var sb = new StringBuilder();
        sb.AppendLine("Shared skill library. A skill is a reusable instruction pack (a SKILL.md plus optional files) that the user maintains once and shares across all of their Claude accounts.");
        sb.AppendLine("When the user's request matches a skill's description, call read_skill with its name BEFORE starting the work, then follow the instructions in it. Use read_skill_file for any extra file the skill refers to.");
        if (skills.Count == 0)
        {
            sb.AppendLine("The library is currently empty.");
        }
        else
        {
            sb.AppendLine("Available skills:");
            foreach (var s in skills) sb.AppendLine("- " + s.Id + ": " + Short(s.Description, 400));
        }
        return sb.ToString();
    }

    // ---------------- tools/list ----------------

    static JsonObject Schema(params string[][] props)
    {
        var properties = new JsonObject();
        var required = new JsonArray();
        foreach (var pr in props)
        {
            properties[pr[0]] = new JsonObject { ["type"] = "string", ["description"] = pr[1] };
            required.Add(pr[0]);
        }
        var o = new JsonObject();
        o["type"] = "object";
        o["properties"] = properties;
        if (required.Count > 0) o["required"] = required;
        return o;
    }

    static JsonObject Tool(string name, string description, JsonObject schema)
    {
        var t = new JsonObject();
        t["name"] = name;
        t["description"] = description;
        t["inputSchema"] = schema;
        // Honest hints for the client: these tools only read the user's own skill files and change nothing.
        t["annotations"] = new JsonObject
        {
            ["readOnlyHint"] = true,
            ["destructiveHint"] = false,
            ["idempotentHint"] = true,
            ["openWorldHint"] = false
        };
        return t;
    }

    static JsonNode ToolsList()
    {
        // The current skill list is also part of the tool description: when the client re-lists the tools it learns about new skills
        string catalog = "";
        try
        {
            var skills = Visible();
            if (skills.Count > 0)
                catalog = " Available skills: " + string.Join("; ", skills.Select(s => s.Id + " (" + Short(s.Description, 160) + ")"));
        }
        catch { }

        var tools = new JsonArray();
        tools.Add(Tool("list_skills",
            "List every skill in the user's shared skill library, with a short description of when to use each.",
            Schema()));
        tools.Add(Tool("read_skill",
            "Read the full SKILL.md of a skill and see which extra files it contains. Call this before doing work that a skill covers, then follow it." + catalog,
            Schema(new[] { "name", "Skill name exactly as shown by list_skills" })));
        tools.Add(Tool("read_skill_file",
            "Read an extra text file that belongs to a skill (a path relative to the skill folder, as listed by read_skill).",
            Schema(new[] { "name", "Skill name" }, new[] { "path", "File path relative to the skill folder, e.g. references/guide.md" })));
        return new JsonObject { ["tools"] = tools };
    }

    // ---------------- tools/call ----------------

    static JsonObject TextResult(string text, bool isError)
    {
        var content = new JsonArray();
        content.Add(new JsonObject { ["type"] = "text", ["text"] = text });
        var r = new JsonObject();
        r["content"] = content;
        if (isError) r["isError"] = true;
        return r;
    }

    static string Arg(JsonObject args, string key)
    {
        return (args != null && args[key] != null) ? args[key].ToString() : null;
    }

    static JsonNode ToolsCall(JsonObject p)
    {
        string name = (p != null && p["name"] != null) ? p["name"].ToString() : null;
        var args = p == null ? null : p["arguments"] as JsonObject;
        try
        {
            switch (name)
            {
                case "list_skills": return TextResult(ListSkills(), false);
                case "read_skill": return TextResult(ReadSkill(Arg(args, "name")), false);
                case "read_skill_file": return TextResult(ReadSkillFile(Arg(args, "name"), Arg(args, "path")), false);
                default: return TextResult("Unknown tool: " + name, true);
            }
        }
        catch (Exception e)
        {
            Log.Write("[mcp] tool error (" + name + "): " + e.Message);
            return TextResult(e.Message, true);
        }
    }

    static string ListSkills()
    {
        var skills = Visible();
        if (skills.Count == 0) return "The skill library is empty.";
        var sb = new StringBuilder();
        foreach (var s in skills) sb.AppendLine("- " + s.Id + ": " + Short(s.Description, 600));
        return sb.ToString();
    }

    static SkillInfo FindIn(List<SkillInfo> list, string nameOrId)
    {
        if (string.IsNullOrWhiteSpace(nameOrId)) return null;
        return list.FirstOrDefault(x => string.Equals(x.Id, nameOrId, StringComparison.OrdinalIgnoreCase))
            ?? list.FirstOrDefault(x => string.Equals(x.Name, nameOrId, StringComparison.OrdinalIgnoreCase));
    }

    static SkillInfo FindEnabled(string name)
    {
        var visible = Visible();
        var s = FindIn(visible, name);
        if (s == null)
        {
            var names = string.Join(", ", visible.Select(x => x.Id));
            throw new InvalidOperationException("Skill not found: " + name + ". Available: " + (names.Length == 0 ? "(none)" : names));
        }
        return s;
    }

    static string ReadSkill(string name)
    {
        var s = FindEnabled(name);
        var text = File.ReadAllText(Path.Combine(s.Dir, "SKILL.md"), Encoding.UTF8);
        var sb = new StringBuilder();
        sb.AppendLine(text.TrimEnd());
        var files = new List<string>();
        foreach (var f in Directory.EnumerateFiles(s.Dir, "*", SearchOption.AllDirectories))
        {
            var rel = f.Substring(s.Dir.Length).TrimStart('\\', '/').Replace('\\', '/');
            if (string.Equals(rel, "SKILL.md", StringComparison.OrdinalIgnoreCase)) continue;
            files.Add(rel + " (" + SkillLibrary.FormatSize(new FileInfo(f).Length) + ")");
            if (files.Count >= 300) break;
        }
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine("Skill folder on the user's computer: " + s.Dir);
        if (files.Count > 0)
        {
            sb.AppendLine("Other files in this skill (read them with read_skill_file):");
            foreach (var f in files) sb.AppendLine("- " + f);
        }
        return sb.ToString();
    }

    static string ReadSkillFile(string name, string path)
    {
        var s = FindEnabled(name);
        if (string.IsNullOrWhiteSpace(path)) throw new InvalidOperationException("path is required.");
        var baseDir = Path.GetFullPath(s.Dir).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(s.Dir, path.Replace('/', Path.DirectorySeparatorChar)));
        if (!full.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Path is outside the skill folder.");
        if (!File.Exists(full)) throw new InvalidOperationException("File not found: " + path);
        var fi = new FileInfo(full);
        if (fi.Length > MaxFileBytes) throw new InvalidOperationException("File is too large (" + SkillLibrary.FormatSize(fi.Length) + ").");
        var bytes = File.ReadAllBytes(full);
        for (int i = 0; i < Math.Min(bytes.Length, 4096); i++)
            if (bytes[i] == 0) return "(binary file, " + SkillLibrary.FormatSize(fi.Length) + ", not shown)";
        return new UTF8Encoding(false).GetString(bytes);
    }
}
