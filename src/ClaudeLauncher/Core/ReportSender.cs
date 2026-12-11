using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace ClaudeLauncher.Core;

/// <summary>
/// Sends a problem report (what the person typed + optionally the diagnostics report) to the developer.
/// Where it goes is decided when the app is built: the release workflow writes the address of a Discord webhook (or any
/// other endpoint that accepts a JSON POST) into the exe. When no address was built in, <see cref="Configured"/> is false
/// and the app falls back to opening GitHub's "new issue" page.
/// </summary>
public static class ReportSender
{
    public const int MaxMessage = 1500;
    public const int MaxContact = 100;
    const int MaxReportBytes = 400 * 1024;
    const int CooldownSeconds = 60;

    static DateTime _lastSent = DateTime.MinValue;
    static HttpClient _http;

    static HttpClient Http
    {
        get
        {
            if (_http == null)
            {
                var h = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
                h.DefaultRequestHeaders.UserAgent.ParseAdd("ClaudeProfiles/" + AppPaths.Version);
                _http = h;
            }
            return _http;
        }
    }

    // ---------------- Where reports go ----------------

    /// <summary>The address built into this exe (empty when none).</summary>
    public static string Endpoint
    {
        get
        {
            try
            {
                foreach (var a in typeof(ReportSender).Assembly.GetCustomAttributes(typeof(AssemblyMetadataAttribute), false))
                {
                    var m = (AssemblyMetadataAttribute)a;
                    if (m.Key == "ReportEndpoint") return (m.Value ?? "").Trim();
                }
            }
            catch { }
            return "";
        }
    }

    public static bool Configured { get { return IsValidEndpoint(Endpoint); } }

    /// <summary>https only (plain http is accepted for localhost, which the tests use).</summary>
    public static bool IsValidEndpoint(string url)
    {
        Uri u;
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out u)) return false;
        if (u.Scheme == Uri.UriSchemeHttps) return true;
        return u.Scheme == Uri.UriSchemeHttp && u.IsLoopback;
    }

    public static bool IsDiscord(string url)
    {
        Uri u;
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out u)) return false;
        var h = u.Host.ToLowerInvariant();
        bool host = h == "discord.com" || h == "discordapp.com" || h.EndsWith(".discord.com") || h.EndsWith(".discordapp.com");
        return host && u.AbsolutePath.StartsWith("/api/webhooks/", StringComparison.OrdinalIgnoreCase);
    }

    // ---------------- Building the message ----------------

    static string Clip(string s, int max)
    {
        s = (s ?? "").Trim();
        return s.Length <= max ? s : s.Substring(0, max);
    }

    static string Header()
    {
        return "Claude Profiles v" + AppPaths.Version + " | Windows " + Environment.OSVersion.Version + " | " + Loc.Language;
    }

    /// <summary>The text of the Discord message (at most 2000 characters, the Discord limit).</summary>
    public static string BuildContent(string message, string contact, bool hasReport)
    {
        var sb = new StringBuilder();
        sb.AppendLine("**New problem report** | " + Header());
        if (!string.IsNullOrWhiteSpace(contact)) sb.AppendLine("**Contact:** " + Clip(contact, MaxContact));
        sb.AppendLine(hasReport ? "**Diagnostics report:** attached" : "**Diagnostics report:** not included");
        sb.AppendLine();
        sb.Append(Clip(message, MaxMessage));
        var t = sb.ToString();
        return t.Length <= 1990 ? t : t.Substring(0, 1990);
    }

    public static string BuildJson(string message, string contact, string report)
    {
        var o = new JsonObject
        {
            ["type"] = "report",
            ["app"] = "Claude Profiles",
            ["version"] = AppPaths.Version,
            ["windows"] = Environment.OSVersion.Version.ToString(),
            ["language"] = Loc.Language,
            ["message"] = Clip(message, MaxMessage),
            ["contact"] = Clip(contact, MaxContact),
            ["report"] = report ?? ""
        };
        return o.ToJsonString();
    }

    public static string BuildInstallJson()
    {
        var o = new JsonObject
        {
            ["type"] = "install",
            ["app"] = "Claude Profiles",
            ["version"] = AppPaths.Version,
            ["windows"] = Environment.OSVersion.Version.ToString(),
            ["language"] = Loc.Language
        };
        return o.ToJsonString();
    }

    /// <summary>Seconds the person still has to wait before another report can be sent (0 = go ahead).</summary>
    public static int WaitSeconds()
    {
        var left = CooldownSeconds - (int)(DateTime.UtcNow - _lastSent).TotalSeconds;
        return left > 0 && _lastSent != DateTime.MinValue ? left : 0;
    }

    internal static void ResetCooldown() { _lastSent = DateTime.MinValue; }

    // ---------------- Sending ----------------

    /// <summary>
    /// Sends the report. Returns null on success, otherwise a short message for the person.
    /// The user's Windows name is replaced in the text and the report; the contact is sent as typed.
    /// </summary>
    public static Task<string> SendAsync(string endpoint, string message, string contact, string report)
    {
        return SendCore(endpoint, message, contact, report, IsDiscord(endpoint));
    }

    internal static async Task<string> SendCore(string endpoint, string message, string contact, string report, bool discord)
    {
        if (!IsValidEndpoint(endpoint)) return Loc.T("Sending is not set up in this build.", "Bu sürümde otomatik gönderim ayarlı değil.");
        message = IssueReport.Anonymize((message ?? "").Trim());
        if (message.Length < 3) return Loc.T("Please describe the problem first.", "Lütfen önce sorunu yaz.");
        var wait = WaitSeconds();
        if (wait > 0) return Loc.T("Please wait " + wait + " seconds before sending another report.", "Başka bir rapor göndermeden önce " + wait + " saniye bekle.");

        string rep = null;
        if (!string.IsNullOrEmpty(report))
        {
            rep = IssueReport.Anonymize(report);
            if (Encoding.UTF8.GetByteCount(rep) > MaxReportBytes) rep = rep.Substring(0, MaxReportBytes / 4) + "\n[... cut: report too long ...]";
        }

        try
        {
            HttpContent body;
            if (discord)
            {
                var form = new MultipartFormDataContent();
                var payload = new JsonObject
                {
                    ["username"] = "Claude Profiles",
                    ["content"] = BuildContent(message, contact, rep != null),
                    ["allowed_mentions"] = new JsonObject { ["parse"] = new JsonArray() }   // nobody gets pinged by what a user typed
                };
                form.Add(new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"), "payload_json");
                if (rep != null)
                {
                    var file = new ByteArrayContent(Encoding.UTF8.GetBytes(rep));
                    file.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
                    form.Add(file, "files[0]", "diagnostics.txt");
                }
                body = form;
            }
            else
            {
                body = new StringContent(BuildJson(message, contact, rep), Encoding.UTF8, "application/json");
            }

            using (body)
            using (var resp = await Http.PostAsync(endpoint.Trim(), body).ConfigureAwait(false))
            {
                var code = (int)resp.StatusCode;
                if (code >= 200 && code < 300) { _lastSent = DateTime.UtcNow; return null; }
                if (code == 429) return Loc.T("The report service is busy. Please try again in a few minutes.", "Rapor servisi şu an yoğun. Birkaç dakika sonra tekrar dene.");
                Log.Write("Report send failed: HTTP " + code);
                return Loc.T("The report could not be sent (server answered " + code + ").", "Rapor gönderilemedi (sunucu " + code + " yanıtı verdi).");
            }
        }
        catch (TaskCanceledException)
        {
            return Loc.T("The report could not be sent: the connection timed out.", "Rapor gönderilemedi: bağlantı zaman aşımına uğradı.");
        }
        catch (Exception e)
        {
            Log.Write("Report send failed: " + e.Message);
            return Loc.T("The report could not be sent: ", "Rapor gönderilemedi: ") + e.Message;
        }
    }

    // ---------------- One-time "new install" note ----------------

    /// <summary>The text of the Discord message for a new install.</summary>
    public static string BuildInstallContent() { return "**New install** | " + Header(); }

    /// <summary>Sends the one-time "this app was installed" note (version, Windows version, language; nothing else). Returns null on success.</summary>
    public static Task<string> SendInstallAsync(string endpoint)
    {
        return SendInstallCore(endpoint, IsDiscord(endpoint));
    }

    internal static async Task<string> SendInstallCore(string endpoint, bool discord)
    {
        if (!IsValidEndpoint(endpoint)) return "not set up";
        try
        {
            HttpContent body;
            if (discord)
            {
                var payload = new JsonObject
                {
                    ["username"] = "Claude Profiles",
                    ["content"] = BuildInstallContent(),
                    ["allowed_mentions"] = new JsonObject { ["parse"] = new JsonArray() }
                };
                body = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
            }
            else body = new StringContent(BuildInstallJson(), Encoding.UTF8, "application/json");

            using (body)
            using (var resp = await Http.PostAsync(endpoint.Trim(), body).ConfigureAwait(false))
            {
                var code = (int)resp.StatusCode;
                if (code >= 200 && code < 300) return null;
                return "HTTP " + code;
            }
        }
        catch (Exception e) { return e.Message; }
    }
}
