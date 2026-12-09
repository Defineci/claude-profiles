using System;
using System.Threading;
using System.Windows;
using ClaudeLauncher.Core;
using ClaudeLauncher.UI;

namespace ClaudeLauncher;

public static class Program
{
    const string MutexName = @"Local\ClaudeProfiles.Single";
    const string ShowEventName = @"Local\ClaudeProfiles.Show";

    [STAThread]
    public static int Main(string[] args)
    {
        // Bridge mode: Claude starts this exe with "--mcp"; no window is shown.
        if (Array.IndexOf(args, "--mcp") >= 0)
        {
            int profile = 0;
            int pi = Array.IndexOf(args, "--profile");
            if (pi >= 0 && pi + 1 < args.Length) int.TryParse(args[pi + 1], out profile);
            return McpBridge.Run(profile);
        }

        // Uninstall cleanup: called by the uninstaller; no window is shown.
        // Removes the "claude-skills" bridge entry from the profiles' settings (the exe is about to disappear).
        foreach (var a in args)
        {
            if (a != "--cleanup") continue;
            try
            {
                foreach (var problem in SyncService.RemoveBridgeFromAll()) Log.Write("cleanup: " + problem);
            }
            catch (Exception x) { Log.Write("cleanup error: " + x.Message); }
            return 0;
        }

        bool minimized = Array.IndexOf(args, "--minimized") >= 0;
        // "--restart": the previous instance is shutting down (language change, update); wait for it to let go.
        bool restart = Array.IndexOf(args, "--restart") >= 0;

        bool created = false;
        Mutex mutex = null;
        for (int i = 0; i < (restart ? 50 : 1); i++)
        {
            mutex = new Mutex(true, MutexName, out created);
            if (created) break;
            mutex.Dispose();
            mutex = null;
            Thread.Sleep(200);
        }
        if (!created)
        {
            // Already running: ask the existing copy to show its main window.
            try { using (var ev = EventWaitHandle.OpenExisting(ShowEventName)) ev.Set(); } catch { }
            return 0;
        }

        var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

        AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Write("Unhandled error: " + e.ExceptionObject);

        var app = new App(minimized);
        app.DispatcherUnhandledException += (s, e) =>
        {
            Log.Write("UI error: " + e.Exception);
            e.Handled = true;      // a single error must not take the whole app down
        };

        var reg = ThreadPool.RegisterWaitForSingleObject(showEvent,
            (state, timedOut) => { app.Dispatcher.BeginInvoke(new Action(() => app.OpenMain())); },
            null, Timeout.Infinite, false);

        int rc = app.Run();

        try { reg.Unregister(null); } catch { }
        try { mutex.ReleaseMutex(); } catch { }
        return rc;
    }
}
