using System;
using System.IO;
using System.Text;

namespace ClaudeLauncher.Core;

public static class AppPaths
{
    public const string AppName = "Claude Profiles";
    /// <summary>Taken from the assembly, so the .csproj &lt;Version&gt; is the single place to change.</summary>
    public static readonly string Version = ReadVersion();

    static string ReadVersion()
    {
        try
        {
            var v = typeof(AppPaths).Assembly.GetName().Version;
            if (v != null) return v.Major + "." + v.Minor + "." + Math.Max(0, v.Build);
        }
        catch { }
        return "0.0.0";
    }

    /// <summary>The app's own settings/log folder (writable for every user).</summary>
    public static readonly string DataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeLauncher");

    public static string SettingsFile { get { return Path.Combine(DataDir, "settings.json"); } }
    public static string LogFile { get { return Path.Combine(DataDir, "launcher-log.txt"); } }

    public static string ExePath { get { return Environment.ProcessPath ?? ""; } }

    public static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
}

public static class Log
{
    static readonly object Gate = new object();

    public static void Write(string msg)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(AppPaths.DataDir);
                var f = AppPaths.LogFile;
                if (File.Exists(f) && new FileInfo(f).Length > 512 * 1024) File.Delete(f);
                File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch { }
    }

    public static string Tail(int lines)
    {
        try
        {
            if (!File.Exists(AppPaths.LogFile)) return "(no log)";
            var all = File.ReadAllLines(AppPaths.LogFile, Encoding.UTF8);
            var start = Math.Max(0, all.Length - lines);
            return string.Join(Environment.NewLine, all, start, all.Length - start);
        }
        catch (Exception e) { return "(could not read log: " + e.Message + ")"; }
    }
}
