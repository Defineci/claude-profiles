using System;
using System.IO;
using System.Runtime.CompilerServices;
using ClaudeLauncher.Core;

/// <summary>
/// Checks for Core\ImageStore.cs. They run from a module initializer, i.e. before the main harness starts,
/// so the big Harness.cs does not have to change; a failure ends the process with exit code 1.
/// </summary>
static class ImageStoreChecks
{
    [ModuleInitializer]
    internal static void Run()
    {
        // The harness starts itself as the "--mcp" bridge to test it; that child process must keep its output clean.
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "--mcp") >= 0) return;

        int n = 0, fails = 0;
        Action<string, bool> check = (name, ok) =>
        {
            n++;
            if (!ok) { fails++; Console.Error.WriteLine("FAIL ImageStore: " + name); }
        };
        Func<string, bool> safe = s =>
        {
            foreach (var c in s)
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_' || c == '~')) return false;
            return true;
        };

        check("plain id stays as it is", ImageStore.Sanitize("my-skill_2") == "my-skill_2");
        check("empty and null ids do not throw", ImageStore.Sanitize("") == "" && ImageStore.Sanitize(null) == "");
        check("space and underscore differ", ImageStore.Sanitize("a b") != ImageStore.Sanitize("a_b"));
        check("dot and slash cannot get through", safe(ImageStore.Sanitize("../../evil\\x:y*z?.png")));
        check("non-ASCII ids are safe", safe(ImageStore.Sanitize("ışık ü ö ç ğ 日本語 🙂")));
        check("non-ASCII ids stay different", ImageStore.Sanitize("ışık") != ImageStore.Sanitize("isik"));

        var long1 = new string('a', 300) + "1";
        var long2 = new string('a', 300) + "2";
        check("long id is shortened", ImageStore.Sanitize(long1).Length <= 100);
        check("long ids with the same start stay different", ImageStore.Sanitize(long1) != ImageStore.Sanitize(long2));
        check("long id name is stable", ImageStore.Sanitize(long1) == ImageStore.Sanitize(long1));

        var fn = ImageStore.FileName(ImageStore.Skill, "x");
        check("file name has kind and .png", fn.StartsWith("skill-") && fn.EndsWith(".png"));
        check("kinds do not share names", ImageStore.FileName(ImageStore.Skill, "x") != ImageStore.FileName(ImageStore.Mcp, "x"));
        check("path stays inside the images folder",
            string.Equals(Path.GetFullPath(Path.GetDirectoryName(ImageStore.PathFor(ImageStore.Profile, "../../1"))), Path.GetFullPath(ImageStore.Dir)));

        var id = "selftest-" + Guid.NewGuid().ToString("N");
        check("no picture at first", !ImageStore.Has(ImageStore.Skill, id) && ImageStore.Stamp(ImageStore.Skill, id) == 0);
        check("empty bytes are refused", !ImageStore.Save(ImageStore.Skill, id, new byte[0]) && !ImageStore.Save(ImageStore.Skill, id, null));
        check("save works", ImageStore.Save(ImageStore.Skill, id, new byte[] { 1, 2, 3 }));
        check("picture is there", ImageStore.Has(ImageStore.Skill, id) && ImageStore.Stamp(ImageStore.Skill, id) != 0);
        check("saved bytes are what was given", File.ReadAllBytes(ImageStore.PathFor(ImageStore.Skill, id)).Length == 3);
        check("saving again replaces", ImageStore.Save(ImageStore.Skill, id, new byte[] { 9, 9, 9, 9, 9 }) && File.ReadAllBytes(ImageStore.PathFor(ImageStore.Skill, id)).Length == 5);
        check("no temp file is left behind", !File.Exists(ImageStore.PathFor(ImageStore.Skill, id) + ".tmp"));
        ImageStore.Delete(ImageStore.Skill, id);
        check("delete works", !ImageStore.Has(ImageStore.Skill, id));
        ImageStore.Delete(ImageStore.Skill, id);
        check("deleting twice is harmless", !ImageStore.Has(ImageStore.Skill, id));

        // Silent when everything is fine (only failures are reported).
        if (fails > 0) { Console.Error.WriteLine(fails + " of " + n + " ImageStore check(s) failed"); Environment.Exit(1); }
    }
}
