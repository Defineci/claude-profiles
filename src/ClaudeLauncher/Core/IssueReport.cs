using System;
using System.Text;
using System.Text.RegularExpressions;

namespace ClaudeLauncher.Core;

/// <summary>Helps people report a problem on GitHub without leaking their Windows user name.</summary>
public static class IssueReport
{
    /// <summary>Replaces the user profile folder and the user name in a report with neutral placeholders.</summary>
    public static string Anonymize(string text, string userProfile, string userName)
    {
        if (string.IsNullOrEmpty(text)) return text ?? "";
        var t = text;
        if (!string.IsNullOrWhiteSpace(userProfile) && userProfile.Length > 3)
        {
            t = Regex.Replace(t, Regex.Escape(userProfile.TrimEnd('\\', '/')), "%USERPROFILE%", RegexOptions.IgnoreCase);
            var fwd = userProfile.TrimEnd('\\', '/').Replace('\\', '/');
            t = Regex.Replace(t, Regex.Escape(fwd), "%USERPROFILE%", RegexOptions.IgnoreCase);
        }
        if (!string.IsNullOrWhiteSpace(userName) && userName.Trim().Length >= 3)
            t = Regex.Replace(t, @"(?<![A-Za-z0-9])" + Regex.Escape(userName.Trim()) + @"(?![A-Za-z0-9])", "<user>", RegexOptions.IgnoreCase);
        return t;
    }

    public static string Anonymize(string text)
    {
        return Anonymize(text, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.UserName);
    }

    /// <summary>The "new issue" page of this project, with a short template already filled in.</summary>
    public static string NewIssueUrl()
    {
        var sb = new StringBuilder();
        sb.AppendLine("**What happened?**");
        sb.AppendLine("<!-- Describe the problem in a few words. -->");
        sb.AppendLine();
        sb.AppendLine("**What did you expect?**");
        sb.AppendLine();
        sb.AppendLine("**Steps to reproduce**");
        sb.AppendLine("1. ");
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine("App version: " + AppPaths.Version + " | Windows: " + Environment.OSVersion.Version + " | Language: " + Loc.Language);
        sb.AppendLine();
        sb.AppendLine("<details><summary>Diagnostics report</summary>");
        sb.AppendLine();
        sb.AppendLine("```");
        sb.AppendLine("(paste the report here - the app copied it to your clipboard)");
        sb.AppendLine("```");
        sb.AppendLine("</details>");
        return "https://github.com/" + UpdateService.Repo + "/issues/new?title=" + Uri.EscapeDataString("[Bug] ")
            + "&body=" + Uri.EscapeDataString(sb.ToString());
    }
}
