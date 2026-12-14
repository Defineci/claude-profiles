using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace ClaudeLauncher.Core;

public sealed class ClaudeProc
{
    public int Pid;
    public string CommandLine;
}

/// <summary>
/// Reads running claude.exe processes and their command lines (which profile is open?).
/// The primary method is the Windows API directly (NtQueryInformationProcess), no extra package needed.
/// Falls back to PowerShell/CIM if no process command line can be read.
/// </summary>
public static class ProcessUtil
{
    const string Udd = "--user-data-dir=";

    /// <summary>For the diagnostic report: the method used in the last read.</summary>
    public static string LastMethod = "NT";

    [DllImport("ntdll.dll")]
    static extern int NtQueryInformationProcess(IntPtr h, int cls, IntPtr buf, int len, out int ret);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr h);

    static bool _forcePs;
    static int _ntFailures;

    public static List<ClaudeProc> GetClaudeProcesses()
    {
        var list = new List<ClaudeProc>();
        Process[] procs;
        try { procs = Process.GetProcessesByName("claude"); }
        catch { return list; }

        int readable = 0;
        foreach (var p in procs)
        {
            string cl = null;
            if (!_forcePs)
            {
                try { cl = GetCommandLineNt(p.Id); } catch { cl = null; }
            }
            if (cl != null) readable++;
            list.Add(new ClaudeProc { Pid = p.Id, CommandLine = cl });
            try { p.Dispose(); } catch { }
        }

        if (list.Count > 0 && readable == 0)
        {
            // None could be read. This can happen for one scan (a process that has just started), so the slow PowerShell
            // method only becomes permanent after several failed scans in a row; until then the fast method is tried again.
            if (++_ntFailures >= 3) _forcePs = true;
            FillViaPowerShell(list);
        }
        else
        {
            if (readable > 0) _ntFailures = 0;
            LastMethod = _forcePs ? "PowerShell" : "NT";
        }
        return list;
    }

    /// <summary>ProcessCommandLineInformation (60): Windows 8.1+, limited query permission is enough.</summary>
    static string GetCommandLineNt(int pid)
    {
        IntPtr h = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, pid);
        if (h == IntPtr.Zero) return null;
        try
        {
            int need;
            NtQueryInformationProcess(h, 60, IntPtr.Zero, 0, out need);
            if (need <= 0 || need > (1 << 20)) return null;
            IntPtr buf = Marshal.AllocHGlobal(need);
            try
            {
                int ret;
                int st = NtQueryInformationProcess(h, 60, buf, need, out ret);
                if (st != 0) return null;
                // UNICODE_STRING: ushort Length, ushort MaximumLength, (padding), IntPtr Buffer
                int bytes = (ushort)Marshal.ReadInt16(buf, 0);
                IntPtr str = Marshal.ReadIntPtr(buf, IntPtr.Size);
                if (str == IntPtr.Zero || bytes <= 0) return "";
                return Marshal.PtrToStringUni(str, bytes / 2);
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
        finally { CloseHandle(h); }
    }

    static void FillViaPowerShell(List<ClaudeProc> list)
    {
        LastMethod = "PowerShell";
        try
        {
            var script = "[Console]::OutputEncoding=[Text.Encoding]::UTF8; " +
                         "Get-CimInstance Win32_Process -Filter \"Name='claude.exe'\" | ForEach-Object { [string]$_.ProcessId + [char]9 + $_.CommandLine }";
            var enc = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -EncodedCommand " + enc)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                StandardOutputEncoding = Encoding.UTF8
            };
            using (var p = Process.Start(psi))
            {
                var text = p.StandardOutput.ReadToEnd();
                p.WaitForExit(15000);
                foreach (var line in text.Split('\n'))
                {
                    var t = line.TrimEnd('\r');
                    int tab = t.IndexOf('\t');
                    if (tab <= 0) continue;
                    int pid;
                    if (!int.TryParse(t.Substring(0, tab), out pid)) continue;
                    foreach (var c in list) if (c.Pid == pid) c.CommandLine = t.Substring(tab + 1);
                }
            }
        }
        catch (Exception e) { Log.Write("PowerShell process read error: " + e.Message); }
    }

    /// <summary>
    /// Extracts N from the --user-data-dir=&lt;root&gt;\profilN value in the command line. 0 if there is no match.
    /// A digit must not follow the number, so that profil1 and profil10 are not confused.
    /// </summary>
    public static int ProfileNumberFromCommandLine(string cl, string root)
    {
        if (string.IsNullOrEmpty(cl) || string.IsNullOrEmpty(root)) return 0;
        int i = cl.IndexOf(Udd, StringComparison.OrdinalIgnoreCase);
        if (i < 0) return 0;
        string rest = cl.Substring(i + Udd.Length).TrimStart('"').Replace('/', '\\');
        string r = root.Replace('/', '\\').TrimEnd('\\');
        if (!rest.StartsWith(r, StringComparison.OrdinalIgnoreCase)) return 0;
        rest = rest.Substring(r.Length);
        var m = Regex.Match(rest, @"^\\+profil(\d+)(?!\d)", RegexOptions.IgnoreCase);
        return m.Success ? int.Parse(m.Groups[1].Value) : 0;
    }
}
