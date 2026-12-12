using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ClaudeLauncher.Core;

public class UpdateInfo
{
    public string Tag = "";
    public Version Latest;
    public string PageUrl = "";
    public string SetupUrl = "";
    public string Notes = "";
    public bool Newer;
}

/// <summary>
/// Looks for a newer release on GitHub and (for the installed copy) downloads and runs its setup.
/// Only the public GitHub Releases API is used; nothing about the user is sent.
/// </summary>
public static class UpdateService
{
    public const string Repo = "Defineci/claude-profiles";
    public const string SetupAssetName = "ClaudeProfiles-Setup.exe";
    public static string ReleasesPage { get { return "https://github.com/" + Repo + "/releases"; } }

    static HttpClient _http;
    static HttpClient Http
    {
        get
        {
            if (_http == null)
            {
                var h = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
                h.DefaultRequestHeaders.UserAgent.ParseAdd("ClaudeProfiles/" + AppPaths.Version);
                h.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                _http = h;
            }
            return _http;
        }
    }

    /// <summary>"v1.3.0" / "1.3" / "V1.3.0-beta" -> Version; null if it does not look like a version.</summary>
    public static Version ParseVersion(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var t = text.Trim().TrimStart('v', 'V');
        int cut = t.IndexOfAny(new[] { '-', '+', ' ' });
        if (cut >= 0) t = t.Substring(0, cut);
        Version v;
        if (!Version.TryParse(t, out v)) return null;
        return new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));
    }

    /// <summary>Reads the JSON of GET /releases/latest. Returns null when it is unusable.</summary>
    public static UpdateInfo ParseRelease(string json, Version current)
    {
        try
        {
            var o = JsonNode.Parse(json) as JsonObject;
            if (o == null) return null;
            var tag = (string)o["tag_name"] ?? "";
            var ver = ParseVersion(tag);
            if (ver == null) return null;
            var u = new UpdateInfo { Tag = tag, Latest = ver };
            u.PageUrl = (string)o["html_url"] ?? ReleasesPage;
            u.Notes = (string)o["body"] ?? "";
            var assets = o["assets"] as JsonArray;
            if (assets != null)
                foreach (var a in assets)
                {
                    var name = a == null ? null : (string)a["name"];
                    if (string.Equals(name, SetupAssetName, StringComparison.OrdinalIgnoreCase))
                    {
                        var url = (string)a["browser_download_url"] ?? "";
                        if (IsTrustedDownload(url)) u.SetupUrl = url;
                    }
                }
            u.Newer = current != null && ver > current;
            return u;
        }
        catch { return null; }
    }

    /// <summary>Only https downloads from GitHub's own hosts are ever executed.</summary>
    public static bool IsTrustedDownload(string url)
    {
        Uri u;
        if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return false;
        if (u.Scheme != Uri.UriSchemeHttps) return false;
        var h = u.Host.ToLowerInvariant();
        return h == "github.com" || h.EndsWith(".github.com") || h.EndsWith(".githubusercontent.com");
    }

    /// <summary>Blocking; call from a background thread. Returns null (and sets error) when the check failed.</summary>
    public static UpdateInfo Check(out string error)
    {
        error = null;
        try
        {
            using (var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(20)))
            {
                var url = "https://api.github.com/repos/" + Repo + "/releases/latest";
                var resp = Http.GetAsync(url, cts.Token).GetAwaiter().GetResult();
                if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    // No release has been published yet: nothing to update to.
                    return new UpdateInfo { Tag = "", Latest = ParseVersion(AppPaths.Version), PageUrl = ReleasesPage, Newer = false };
                }
                if (!resp.IsSuccessStatusCode) { error = "HTTP " + (int)resp.StatusCode; return null; }
                var json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var info = ParseRelease(json, ParseVersion(AppPaths.Version));
                if (info == null) error = "unexpected answer";
                return info;
            }
        }
        catch (Exception e) { error = e.Message; return null; }
    }

    /// <summary>True when this exe was put there by the setup program (an uninstaller sits next to it).</summary>
    public static bool IsInstalledCopy()
    {
        try
        {
            var dir = Path.GetDirectoryName(AppPaths.ExePath);
            return dir != null && File.Exists(Path.Combine(dir, "unins000.exe"));
        }
        catch { return false; }
    }

    /// <summary>Downloads the setup of the given release and starts it silently. Returns an error text or null.</summary>
    public static string DownloadAndRun(UpdateInfo u, Action<int> progress)
    {
        try
        {
            if (u == null || string.IsNullOrEmpty(u.SetupUrl)) return Loc.T("This release has no installer file.", "Bu sürümde kurulum dosyası yok.");
            if (!IsTrustedDownload(u.SetupUrl)) return Loc.T("The download address is not trusted.", "İndirme adresi güvenilir değil.");

            var dir = Path.Combine(Path.GetTempPath(), "ClaudeProfiles-Update");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, "ClaudeProfiles-Setup-" + u.Latest + ".exe");

            using (var resp = Http.GetAsync(u.SetupUrl, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult())
            {
                if (!resp.IsSuccessStatusCode) return "HTTP " + (int)resp.StatusCode;
                long total = resp.Content.Headers.ContentLength ?? -1;
                using (var src = resp.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
                using (var dst = File.Create(file))
                {
                    var buf = new byte[81920];
                    long got = 0; int last = -1, n;
                    while ((n = src.Read(buf, 0, buf.Length)) > 0)
                    {
                        dst.Write(buf, 0, n);
                        got += n;
                        if (progress != null && total > 0)
                        {
                            int pct = (int)(got * 100 / total);
                            if (pct != last) { last = pct; progress(pct); }
                        }
                    }
                }
            }

            var len = new FileInfo(file).Length;
            if (len < 1024 * 1024) { try { File.Delete(file); } catch { } return Loc.T("The downloaded file looks incomplete.", "İndirilen dosya eksik görünüyor."); }

            Log.Write("update: starting " + file);
            Process.Start(new ProcessStartInfo(file, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /RELAUNCH=1") { UseShellExecute = true });
            return null;
        }
        catch (Exception e)
        {
            Log.Write("update error: " + e.Message);
            return e.Message;
        }
    }
}
