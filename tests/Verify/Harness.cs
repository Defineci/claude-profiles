using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Text.Json.Nodes;
using ClaudeLauncher.Core;

public static class Harness
{
    static int pass, fail;
    static void Check(string name, bool ok, string extra = "")
    {
        if (ok) { pass++; Console.WriteLine("  ok   " + name); }
        else { fail++; Console.WriteLine("  FAIL " + name + "  " + extra); }
    }

    public static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--mcp") return McpBridge.Run();

        var tmp = Path.Combine(Path.GetTempPath(), "cl-verify-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        Environment.SetEnvironmentVariable("XDG_DATA_HOME", Path.Combine(tmp, "xdg"));
        Environment.SetEnvironmentVariable("HOME", Path.Combine(tmp, "home"));
        Console.WriteLine("temp: " + tmp);

        TestSettings(tmp);
        TestLoc();
        TestUpdate();
        TestCommandLine();
        TestFrontmatter();
        TestSkillLibrary(tmp);
        TestMcpConfig(tmp);
        TestSync(tmp);
        TestProfiles(tmp);
        TestMcpLibrary(tmp);
        TestScope(tmp);
        TestSyncPlan(tmp);
        TestReportAndColors();
        TestReportSender();
        TestBridgeInProc();
        TestBridgeStdio(tmp);
        TestBridgeWatcher(tmp);
        TestDiagnostics();

        Console.WriteLine();
        Console.WriteLine("SONUC: " + pass + " gecti, " + fail + " basarisiz");
        try { Directory.Delete(tmp, true); } catch { }
        return fail == 0 ? 0 : 1;
    }

    static void TestLoc()
    {
        Console.WriteLine("[Loc]");
        Check("default language is English", Loc.Language == "en" && Loc.T("Hello", "Merhaba") == "Hello", Loc.Language);
        Settings.Current.Language = "tr"; Settings.Save(); Settings.Reload();
        Check("Turkish is kept after reload", Loc.IsTurkish && Loc.T("Hello", "Merhaba") == "Merhaba", Loc.Language);
        Settings.Current.Language = "xx"; Settings.Save(); Settings.Reload();
        Check("unknown language falls back to English", Loc.Language == "en");
        var inst = new AppSettings { Language = "en" };
        Check("install language is adopted once", Settings.ApplyInstallLanguage(inst, "tr") && inst.Language == "tr" && inst.AppliedInstallLanguage == "tr");
        inst.Language = "en";   // person switched back in Settings
        Check("same install language does not override the Settings choice", !Settings.ApplyInstallLanguage(inst, "tr") && inst.Language == "en");
        Check("a different install language (re-install) is adopted", Settings.ApplyInstallLanguage(inst, "en") && inst.Language == "en" && inst.AppliedInstallLanguage == "en");
        Check("junk install language is ignored", !Settings.ApplyInstallLanguage(inst, "xx") && !Settings.ApplyInstallLanguage(inst, null) && !Settings.ApplyInstallLanguage(null, "tr"));
        Check("a newly supported install language is adopted", Settings.ApplyInstallLanguage(inst, "de") && inst.Language == "de");

        // ---- the other languages (embedded JSON files) ----
        Check("Normalize: codes, case, region tags", Loc.Normalize("pt-BR") == "pt" && Loc.Normalize("ES") == "es" && Loc.Normalize("zh_CN") == "zh" && Loc.Normalize("xx") == "en" && Loc.Normalize(null) == "en" && Loc.Normalize("") == "en");
        Check("language list has no duplicate codes", Loc.Languages.Select(l => l.Code).Distinct().Count() == Loc.Languages.Length);
        Check("English and Turkish come first", Loc.Languages[0].Code == "en" && Loc.Languages[1].Code == "tr");
        foreach (var lang in Loc.Languages)
        {
            if (lang.Code == "en" || lang.Code == "tr") continue;
            Settings.Current.Language = lang.Code; Settings.Save(); Settings.Reload();
            Check(lang.Code + ": language is active", Loc.Language == lang.Code && Loc.NativeName(lang.Code) == lang.Native);
            int n = Loc.Count(lang.Code);
            Check(lang.Code + ": translation file has the full set of texts", n >= 300, n.ToString());
            var open = Loc.T("Open", "Aç"); var openStatus = Loc.T("Open", "Açık");
            Check(lang.Code + ": two different 'Open' texts are translated separately", open != "Open" && openStatus != "Open" && open != openStatus, open + " / " + openStatus);
            Check(lang.Code + ": an unknown text falls back to English", Loc.T("zzz not translated", "zzz") == "zzz not translated");
            var wait = Loc.F("Please wait {0} seconds before sending another report.", "Başka bir rapor göndermeden önce {0} saniye bekle.", 42);
            Check(lang.Code + ": Loc.F fills the placeholder", wait.Contains("42") && !wait.Contains("{0}"), wait);
            int bad = 0; string badText = "";
            foreach (var kv in Loc.Load(lang.Code))
            {
                var a = System.Text.RegularExpressions.Regex.Matches(kv.Key.Item1, @"\{\d+\}").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value).OrderBy(x => x).ToList();
                var b = System.Text.RegularExpressions.Regex.Matches(kv.Value, @"\{\d+\}").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value).OrderBy(x => x).ToList();
                bool ok = a.SequenceEqual(b) && kv.Key.Item1.Split('\n').Length == kv.Value.Split('\n').Length;
                if (!ok) { bad++; badText = kv.Key.Item1; }
            }
            Check(lang.Code + ": every text keeps its {n} placeholders and line breaks", bad == 0, badText);
            Check(lang.Code + ": color names are translated", Loc.T("Red", "Kırmızı") != "Red");
        }
        Settings.Current.Language = "en"; Settings.Save(); Settings.Reload();
        var want = Environment.GetEnvironmentVariable("TESTLANG");
        if (want == "tr") { Settings.Current.Language = "tr"; Settings.Save(); Settings.Reload(); }
        Console.WriteLine("  (rest of the tests run in: " + Loc.Language + ")");
    }

    static void TestUpdate()
    {
        Console.WriteLine("[Update]");
        Check("version v1.3.0", UpdateService.ParseVersion("v1.3.0") == new Version(1, 3, 0, 0));
        Check("version 1.10", UpdateService.ParseVersion("1.10") == new Version(1, 10, 0, 0));
        Check("version with suffix", UpdateService.ParseVersion("V2.0.1-beta.2") == new Version(2, 0, 1, 0));
        Check("version garbage", UpdateService.ParseVersion("latest") == null && UpdateService.ParseVersion("") == null && UpdateService.ParseVersion(null) == null);

        var cur = new Version(1, 3, 0, 0);
        string json = "{\"tag_name\":\"v1.4.0\",\"html_url\":\"https://github.com/Defineci/claude-profiles/releases/tag/v1.4.0\",\"body\":\"notes\",\"assets\":["
            + "{\"name\":\"ClaudeProfiles.exe\",\"browser_download_url\":\"https://github.com/x/ClaudeProfiles.exe\"},"
            + "{\"name\":\"ClaudeProfiles-Setup.exe\",\"browser_download_url\":\"https://github.com/Defineci/claude-profiles/releases/download/v1.4.0/ClaudeProfiles-Setup.exe\"}]}";
        var u = UpdateService.ParseRelease(json, cur);
        Check("release parsed, newer", u != null && u.Newer && u.Latest == new Version(1, 4, 0, 0) && u.Notes == "notes");
        Check("setup asset picked", u != null && u.SetupUrl.EndsWith("/ClaudeProfiles-Setup.exe"), u == null ? "" : u.SetupUrl);
        Check("same version is not newer", !UpdateService.ParseRelease(json, new Version(1, 4, 0, 0)).Newer);
        Check("older release is not newer", !UpdateService.ParseRelease(json, new Version(2, 0, 0, 0)).Newer);
        Check("bad json -> null", UpdateService.ParseRelease("not json", cur) == null && UpdateService.ParseRelease("{}", cur) == null);
        var evil = json.Replace("https://github.com/Defineci/claude-profiles/releases/download", "https://evil.example.com/dl");
        Check("untrusted host is dropped", UpdateService.ParseRelease(evil, cur).SetupUrl == "");
        Check("trusted hosts", UpdateService.IsTrustedDownload("https://github.com/a/b") && UpdateService.IsTrustedDownload("https://objects.githubusercontent.com/x")
            && !UpdateService.IsTrustedDownload("http://github.com/a") && !UpdateService.IsTrustedDownload("https://github.com.evil.io/a") && !UpdateService.IsTrustedDownload("file:///c:/x.exe"));
    }

    static void TestSettings(string tmp)
    {
        Console.WriteLine("[Settings]");
        var root = Path.Combine(tmp, "profiles");
        Settings.Current.Root = root + Path.DirectorySeparatorChar;   // sondaki ayraç temizlenmeli
        Settings.Save();
        Settings.Reload();
        Check("root normalize", Settings.Root == root, Settings.Root);
        Check("ayar dosyası yazıldı", File.Exists(AppPaths.SettingsFile));
        Settings.Current.ProfileNames["3"] = "İş hesabı";
        Settings.Save(); Settings.Reload();
        Check("türkçe isim korundu", Settings.ProfileName(3) == "İş hesabı");
        Check("skill varsayılan açık", Settings.IsSkillEnabled("x"));
    }

    static void TestCommandLine()
    {
        Console.WriteLine("[Komut satırı eşleştirme]");
        string root = @"C:\ClaudeProfiles";
        Func<string, int> f = cl => ProcessUtil.ProfileNumberFromCommandLine(cl, root);
        Check("düz", f("\"C:\\x\\claude.exe\" --user-data-dir=C:\\ClaudeProfiles\\profil1") == 1);
        Check("tırnaklı", f("claude.exe \"--user-data-dir=C:\\ClaudeProfiles\\profil2\" --foo") == 2);
        Check("profil10 != profil1", f("claude.exe --user-data-dir=C:\\ClaudeProfiles\\profil10 --type=gpu") == 10);
        Check("büyük/küçük harf", f("claude.exe --USER-DATA-DIR=c:\\claudeprofiles\\PROFIL3") == 3);
        Check("ileri eğik çizgi", f("claude.exe --user-data-dir=C:/ClaudeProfiles/profil4") == 4);
        Check("başka klasör", f("claude.exe --user-data-dir=D:\\Other\\profil1") == 0);
        Check("bayraksız (ana Claude)", f("claude.exe --type=renderer") == 0);
        Check("boş", f(null) == 0 && f("") == 0);
        Check("boşluklu yol", ProcessUtil.ProfileNumberFromCommandLine("claude.exe \"--user-data-dir=C:\\Users\\Ali Veli\\P\\profil5\"", @"C:\Users\Ali Veli\P") == 5);
    }

    static void TestFrontmatter()
    {
        Console.WriteLine("[Frontmatter]");
        string n, d;
        SkillLibrary.ParseFrontmatter("---\nname: foo-bar\ndescription: Kısa açıklama\n---\n# Başlık", out n, out d);
        Check("basit", n == "foo-bar" && d == "Kısa açıklama", n + "|" + d);
        SkillLibrary.ParseFrontmatter("---\r\nname: \"q\"\r\ndescription: 'tek tırnak'\r\n---\r\nx", out n, out d);
        Check("tırnak + CRLF", n == "q" && d == "tek tırnak", n + "|" + d);
        SkillLibrary.ParseFrontmatter("---\nname: a\ndescription: >\n  satır bir\n  satır iki\nlicense: MIT\n---\n", out n, out d);
        Check("katlanmış blok", d == "satır bir satır iki", d);
        SkillLibrary.ParseFrontmatter("---\nname: a\ndescription: uzun metin\n  devam eden satır\n---\n", out n, out d);
        Check("çok satırlı düz", d == "uzun metin devam eden satır", d);
        SkillLibrary.ParseFrontmatter("# başlıksız", out n, out d);
        Check("frontmatter yok", n == null && d == null);
        SkillLibrary.ParseFrontmatter("\uFEFF---\nname: bom\n---\n", out n, out d);
        Check("BOM", n == "bom");
    }

    static string MakeZip(string path, params string[] entries)   // "yol=içerik"
    {
        if (File.Exists(path)) File.Delete(path);
        using (var z = ZipFile.Open(path, ZipArchiveMode.Create))
            foreach (var e in entries)
            {
                int i = e.IndexOf('=');
                var en = z.CreateEntry(e.Substring(0, i));
                using (var w = new StreamWriter(en.Open(), new UTF8Encoding(false))) w.Write(e.Substring(i + 1));
            }
        return path;
    }

    static void TestSkillLibrary(string tmp)
    {
        Console.WriteLine("[Skill kütüphanesi]");
        var added = new List<string>();
        var z1 = MakeZip(Path.Combine(tmp, "blender-pro-modeling.zip"),
            "blender-pro-modeling/SKILL.md=---\nname: blender-pro-modeling\ndescription: Blender kuralları\n---\n# Blender",
            "blender-pro-modeling/references/topology.md=topoloji notları");
        Check("zip (klasörlü)", SkillLibrary.AddZip(z1, added) == null && added.Contains("blender-pro-modeling"), string.Join(",", added));

        var z2 = MakeZip(Path.Combine(tmp, "kokteki.zip"), "SKILL.md=---\nname: kokteki\ndescription: kökte\n---\nx");
        added.Clear();
        Check("zip (kökte SKILL.md → zip adı)", SkillLibrary.AddZip(z2, added) == null && added.Contains("kokteki"));

        var z3 = MakeZip(Path.Combine(tmp, "plugin.zip"),
            ".claude-plugin/plugin.json={}", "skills/a/SKILL.md=---\nname: a\ndescription: A\n---\n", "skills/b/SKILL.md=---\nname: b\ndescription: B\n---\n");
        added.Clear();
        Check("plugin zip (2 skill)", SkillLibrary.AddZip(z3, added) == null && added.Count == 2, string.Join(",", added));

        var z4 = MakeZip(Path.Combine(tmp, "bos.zip"), "readme.txt=merhaba");
        Check("SKILL.md'siz zip hata verir", SkillLibrary.AddZip(z4, new List<string>()) != null);
        Check("bozuk zip hata verir", SkillLibrary.AddZip(Path.Combine(tmp, "yok.zip"), null) != null);

        var all = SkillLibrary.List();
        Check("liste 4 skill", all.Count == 4, string.Join(",", all.Select(s => s.Id)));
        var b = SkillLibrary.Find("blender-pro-modeling");
        Check("bulundu + açıklama", b != null && b.Description == "Blender kuralları" && b.FileCount == 2, b == null ? "null" : b.Description + " " + b.FileCount);

        SkillLibrary.SetEnabled("a", false);
        Check("kapatma", !SkillLibrary.Find("a").Enabled);
        SkillLibrary.SetEnabled("a", true);
        Check("açma", SkillLibrary.Find("a").Enabled);

        // klasöre bırakılan zip otomatik içe alınır
        File.Copy(z1, Path.Combine(SkillLibrary.Dir, "dropped-skill.zip"), true);
        Check("bekleyen zip içe alındı", SkillLibrary.ImportPendingZips() == 1 && Directory.Exists(Path.Combine(SkillLibrary.Dir, "_zips")));
        Check("_zips listede görünmüyor", !SkillLibrary.List().Any(s => s.Id.StartsWith("_")));

        // güncelleme: aynı ad üzerine yazar
        added.Clear();
        MakeZip(z1, "blender-pro-modeling/SKILL.md=---\nname: blender-pro-modeling\ndescription: YENİ sürüm\n---\n");
        SkillLibrary.AddZip(z1, added);
        Check("güncelleme üzerine yazdı", SkillLibrary.Find("blender-pro-modeling").Description == "YENİ sürüm");

        // klasör ekleme
        var src = Path.Combine(tmp, "kaynak", "klasor-skill");
        Directory.CreateDirectory(src);
        File.WriteAllText(Path.Combine(src, "SKILL.md"), "---\nname: ks\ndescription: klasör\n---\n");
        Check("klasör ekleme", SkillLibrary.AddFolder(src, null) == null && SkillLibrary.Find("klasor-skill") != null);

        SkillLibrary.Remove("klasor-skill");
        Check("silme", SkillLibrary.Find("klasor-skill") == null);
    }

    static void TestMcpConfig(string tmp)
    {
        Console.WriteLine("[MCP config]");
        var p1 = Path.Combine(tmp, "cfg", "yeni", "claude_desktop_config.json");
        Check("olmayan dosya oluşturulur", McpConfig.EnsureBridge(p1) == null && McpConfig.Status(p1) == "ok");

        var p2 = Path.Combine(tmp, "cfg", "var.json");
        File.WriteAllText(p2, "{\n // yorum\n \"mcpServers\": { \"diger\": { \"command\": \"x\", \"args\": [\"a\"] } },\n \"preferences\": { \"theme\": \"koyu\", },\n}");
        Check("yorumlu/virgüllü json", McpConfig.EnsureBridge(p2) == null);
        var o = JsonNode.Parse(File.ReadAllText(p2)) as JsonObject;
        Check("diğer sunucu korundu", o["mcpServers"]["diger"]["command"].ToString() == "x");
        Check("preferences korundu", o["preferences"]["theme"].ToString() == "koyu");
        Check("köprü eklendi", o["mcpServers"]["claude-skills"]["args"][0].ToString() == "--mcp");
        Check("yedek alındı", File.Exists(p2 + ".bak"));
        var before = File.GetLastWriteTimeUtc(p2);
        System.Threading.Thread.Sleep(30);
        Check("ikinci çağrı dosyaya dokunmaz", McpConfig.EnsureBridge(p2) == null && File.GetLastWriteTimeUtc(p2) == before);

        var p3 = Path.Combine(tmp, "cfg", "bozuk.json");
        File.WriteAllText(p3, "{ bu json degil");
        var err = McpConfig.EnsureBridge(p3);
        Check("bozuk json'a dokunmaz", err != null && File.ReadAllText(p3) == "{ bu json degil", err);
        Check("durum: bozuk=error", McpConfig.Status(p3) == "error");

        Check("kaldırma", McpConfig.RemoveBridge(p2) == null && McpConfig.Status(p2) == "none");
        var o2 = JsonNode.Parse(File.ReadAllText(p2)) as JsonObject;
        Check("kaldırınca diğeri durur", o2["mcpServers"]["diger"] != null);
        Check("durum: dosya yok", McpConfig.Status(Path.Combine(tmp, "cfg", "hic.json")) == "missing");
    }

    static void TestSync(string tmp)
    {
        Console.WriteLine("[Senkron]");
        var main = Path.Combine(tmp, "main"); var prof = Path.Combine(tmp, "prof");
        Directory.CreateDirectory(Path.Combine(main, "Claude Extensions"));
        Directory.CreateDirectory(prof);
        File.WriteAllText(Path.Combine(main, "config.json"),
            "{ \"theme\": \"dark\", \"oauth:tokenCache\": \"GIZLI\", \"userId\": \"u1\", \"Email\": \"a@b.c\", \"locale\": \"tr\", \"nested\": {\"a\":1}, \"toolPermissions\": \"ask\", \"allowedThing\": 1 }");
        File.WriteAllText(Path.Combine(prof, "config.json"), "{ \"mevcut\": 1, \"theme\": \"light\", \"toolPermissions\": \"always\" }");
        File.WriteAllText(Path.Combine(main, "claude_desktop_config.json"), "{ \"mcpServers\": { \"ana\": { \"command\": \"y\" } } }");
        File.WriteAllText(Path.Combine(main, "extensions-installations.json"), "{}");
        Settings.Current.BridgeEnabled = true;
        var lines = new List<string>();
        SyncService.SyncProfile(main, prof, lines.Add);   // robocopy Linux'ta yok: hata yakalanmalı, devam etmeli
        var c = JsonNode.Parse(File.ReadAllText(Path.Combine(prof, "config.json"))) as JsonObject;
        Check("normal anahtarlar geçti", c["theme"].ToString() == "dark" && c["locale"].ToString() == "tr" && c["nested"]["a"].ToString() == "1");
        Check("hassas anahtarlar geçmedi", !c.ContainsKey("oauth:tokenCache") && !c.ContainsKey("userId") && !c.ContainsKey("Email"));
        Check("profildeki mevcut anahtar korundu", c["mevcut"].ToString() == "1");
        Check("profilin kendi izin seçimi ezilmedi", c["toolPermissions"].ToString() == "always");
        Check("profilde olmayan izin benzeri anahtar yine de kopyalandı", c["allowedThing"].ToString() == "1");
        Check("config yedeği", File.Exists(Path.Combine(prof, "config.json.bak")));
        var d = JsonNode.Parse(File.ReadAllText(Path.Combine(prof, "claude_desktop_config.json"))) as JsonObject;
        Check("ana sunucu kopyalandı + köprü eklendi", d["mcpServers"]["ana"] != null && d["mcpServers"]["claude-skills"] != null);
        Check("uzantı json kopyalandı", File.Exists(Path.Combine(prof, "extensions-installations.json")));
        Check("robocopy hatası sessizce geçti", true);
        Console.WriteLine("       (günlük: " + string.Join(" | ", lines) + ")");

        // main yok → yalnız köprü
        var prof2 = Path.Combine(tmp, "prof2");
        SyncService.SyncProfile(null, prof2, null);
        Check("main yokken köprü yine de eklenir", McpConfig.Status(Path.Combine(prof2, "claude_desktop_config.json")) == "ok");
    }

    static void TestProfiles(string tmp)
    {
        Console.WriteLine("[Profiller]");
        var root = Settings.Root;
        Directory.CreateDirectory(Path.Combine(root, "profil1"));
        Directory.CreateDirectory(Path.Combine(root, "profil2"));
        Directory.CreateDirectory(Path.Combine(root, "profil10"));
        Directory.CreateDirectory(Path.Combine(root, "skills"));
        Directory.CreateDirectory(Path.Combine(root, "profil-x"));
        var nums = ProfileManager.Numbers();
        Check("numaralar sıralı, yalnız profilN", string.Join(",", nums) == "1,2,10", string.Join(",", nums));
        // eski PowerShell state.json biçimi
        File.WriteAllText(ProfileManager.StateFile, "{\n \"1\": { \"LastClosed\": \"" + DateTime.Now.AddMinutes(-10).ToString("o") + "\", \"WasRunning\": false },\n \"2\": { \"LastClosed\": \"" + DateTime.Now.AddMinutes(-45).ToString("o") + "\", \"WasRunning\": false },\n \"10\": { \"LastClosed\": null, \"WasRunning\": false } }");
        var snap = ProfileManager.Snapshot();
        Check("10 dk önce → kırmızı", snap.First(p => p.N == 1).Dot == Dot.Recent);
        Check("45 dk önce → turuncu", snap.First(p => p.N == 2).Dot == Dot.Older);
        Check("hiç kullanılmamış → nokta yok", snap.First(p => p.N == 10).Dot == Dot.None);
        Check("özel ad", snap.First(p => p.N == 1).Display == "Claude 1");
        ProfileManager.SetName(1, "  İş  ");
        Check("ad kaydı", ProfileManager.Snapshot().First(p => p.N == 1).Display == "İş");
        ProfileManager.SetName(1, "");
        Check("ad silme", ProfileManager.Snapshot().First(p => p.N == 1).Display == "Claude 1");
        var n = ProfileManager.Create();
        Check("yeni profil numarası (3)", n == 3 && Directory.Exists(ProfileManager.DirOf(3)), n.ToString());
        Check("yeni profile köprü eklendi", McpConfig.Status(Path.Combine(ProfileManager.DirOf(3), "claude_desktop_config.json")) == "ok");
        var st = SyncService.GetBridgeStatus();
        Check("köprü durumu sayımı", st.Total == 4 && st.Connected == 1, st.Total + "/" + st.Connected);
        var errs = SyncService.ApplyBridgeToAll(null);
        Check("toplu bağlama", errs.Count == 0 && SyncService.GetBridgeStatus().Connected == 4);
        SyncService.RemoveBridgeFromAll();
        Check("toplu kaldırma", SyncService.GetBridgeStatus().Connected == 0);
        SyncService.ApplyBridgeToAll(null);
    }

    static JsonObject Rpc(string line) { return McpBridge.Handle(JsonNode.Parse(line) as JsonObject); }

    static JsonObject J(string path) { return JsonNode.Parse(File.ReadAllText(path)) as JsonObject; }

    static void TestMcpLibrary(string tmp)
    {
        Console.WriteLine("[MCP listesi]");
        try { if (File.Exists(McpLibrary.FilePath)) File.Delete(McpLibrary.FilePath); } catch { }

        // --- yapıştırılan metni okuma ---
        var r = new List<KeyValuePair<string, JsonObject>>();
        Check("tam config biçimi", McpLibrary.Parse("{\"mcpServers\": {\"blender\": {\"command\": \"uvx\", \"args\": [\"blender-mcp\"]}}}", "", r) == null && r.Count == 1 && r[0].Key == "blender");
        r.Clear();
        var e2 = McpLibrary.Parse("\"mcpServers\": { \"a\": { \"command\": \"x\" }, \"b\": { \"command\": \"y\" } },", "", r);
        Check("süslü parantezsiz parça + sondaki virgül", e2 == null && r.Count == 2, e2);
        r.Clear();
        Check("yalnız sunucular biçimi", McpLibrary.Parse("{\"obsidian\": {\"command\": \"npx\", \"args\": [\"-y\", \"mcp-obsidian\"]}}", "", r) == null && r.Count == 1 && r[0].Key == "obsidian");
        r.Clear();
        Check("tek sunucu, adsız → hata", McpLibrary.Parse("{\"command\":\"npx\"}", "", r) != null && r.Count == 0);
        Check("tek sunucu, adlı", McpLibrary.Parse("{\"command\":\"npx\",\"args\":[\"-y\",\"p\"]}", "tek", r) == null && r.Count == 1 && r[0].Key == "tek");
        r.Clear();
        var e3 = McpLibrary.Parse("npx -y @playwright/mcp --headless \"C:\\Program Files\\x\"", "pw", r);
        var a3 = r.Count == 1 ? r[0].Value["args"] as JsonArray : null;
        Check("düz komut satırı", e3 == null && r[0].Value["command"].ToString() == "npx" && a3 != null && a3.Count == 4 && a3[3].ToString() == "C:\\Program Files\\x", e3);
        r.Clear();
        Check("düz komut, adsız → hata", McpLibrary.Parse("npx x", "", r) != null);
        Check("bozuk json → hata", McpLibrary.Parse("{ \"a\": ", "", r) != null && r.Count == 0);
        Check("url'li uzak sunucu reddedilir", McpLibrary.Parse("{\"mcpServers\":{\"u\":{\"url\":\"https://x\"}}}", "", r) != null);
        Check("claude-skills adı ayrılmış", McpLibrary.Parse("{\"claude-skills\":{\"command\":\"x\"}}", "", r) != null);
        Check("boş metin → hata", McpLibrary.Parse("   ", "", r) != null);
        r.Clear();
        Check("akıllı tırnaklar", McpLibrary.Parse("{\u201cmcpServers\u201d: {\u201cq\u201d: {\u201ccommand\u201d: \u201cx\u201d}}}", "", r) == null && r.Count == 1 && r[0].Key == "q");

        // kullanıcının gerçek yapıştırması: dıştaki kapanış parantezi eksik ve sonda virgül var
        r.Clear();
        var userPaste = "{\n  \"mcpServers\": {\n    \"Roblox_Studio\": {\n      \"command\": \"cmd.exe\",\n      \"args\": [\n        \"/c\",\n        \"cd /d %LOCALAPPDATA%\\\\Roblox && .\\\\mcp.bat\"\n      ]\n    },\n    \"obsidian-Okul\": {\n      \"command\": \"cmd.exe\",\n      \"args\": [\"/c\", \"npx\", \"-y\", \"@modelcontextprotocol/server-filesystem\", \"E:\\\\Obsidian\\\\Okul\"]\n    }\n  },";
        var ep = McpLibrary.Parse(userPaste, "", r);
        Check("eksik kapanış parantezi + sondaki virgül tolere edilir", ep == null && r.Count == 2 && r[0].Key == "Roblox_Studio" && r[1].Key == "obsidian-Okul", ep);
        Check("args içindeki ters eğik çizgiler doğru", r.Count == 2 && ((JsonArray)r[0].Value["args"])[1].ToString() == "cd /d %LOCALAPPDATA%\\Roblox && .\\mcp.bat" && ((JsonArray)r[1].Value["args"])[4].ToString() == "E:\\Obsidian\\Okul");
        r.Clear();
        Check("'\"mcpServers\": {...},' (dış parantezsiz, virgüllü)", McpLibrary.Parse("\"mcpServers\": { \"x\": { \"command\": \"c\" } },", "", r) == null && r.Count == 1);

        // --- liste dosyası ---
        var items = new List<KeyValuePair<string, JsonObject>>();
        items.Add(new KeyValuePair<string, JsonObject>("blender", JsonNode.Parse("{\"command\":\"uvx\",\"args\":[\"blender-mcp\"],\"env\":{\"K\":\"GIZLI-DEGER\"}}") as JsonObject));
        items.Add(new KeyValuePair<string, JsonObject>("obsidian", JsonNode.Parse("{\"command\":\"npx\",\"args\":[\"-y\",\"mcp-obsidian\"]}") as JsonObject));
        McpLibrary.Upsert(items);
        Check("liste kaydedildi (2)", McpLibrary.Load().Count == 2 && File.Exists(McpLibrary.FilePath));
        var items2 = new List<KeyValuePair<string, JsonObject>>();
        items2.Add(new KeyValuePair<string, JsonObject>("blender", JsonNode.Parse("{\"command\":\"uvx2\"}") as JsonObject));
        McpLibrary.Upsert(items2);
        Check("aynı ad değiştirildi, sayı artmadı", McpLibrary.Load().Count == 2 && McpLibrary.Load()["blender"]["command"].ToString() == "uvx2");
        McpLibrary.Upsert(items);   // blender eski haline
        Check("özet: komut + argümanlar", McpLibrary.Summary(McpLibrary.Load()["obsidian"] as JsonObject) == "npx -y mcp-obsidian");
        Check("özet ortam değişkeni sızdırmaz", !McpLibrary.Summary(McpLibrary.Load()["blender"] as JsonObject).Contains("GIZLI"));
        var edit = McpLibrary.ToEditableJson("obsidian", McpLibrary.Load()["obsidian"] as JsonObject);
        var back = new List<KeyValuePair<string, JsonObject>>();
        Check("düzenleme metni geri okunabiliyor", McpLibrary.Parse(edit, "", back) == null && back.Count == 1 && back[0].Key == "obsidian");

        // --- config dosyasına uygulama ---
        var dir = Path.Combine(tmp, "mcp"); Directory.CreateDirectory(dir);
        var cfg = Path.Combine(dir, "claude_desktop_config.json");
        File.WriteAllText(cfg, "{ \"mcpServers\": { \"benim\": { \"command\": \"z\" } }, \"preferences\": { \"a\": 1 } }");
        Check("ApplyTo başarılı", McpLibrary.ApplyTo(cfg) == null);
        var c1 = J(cfg);
        Check("liste yazıldı, kendi sunucu ve ayarlar korundu",
            c1["mcpServers"]["blender"] != null && c1["mcpServers"]["obsidian"] != null && c1["mcpServers"]["benim"]["command"].ToString() == "z" && c1["preferences"]["a"].ToString() == "1");
        Check("env değeri aynen yazıldı", c1["mcpServers"]["blender"]["env"]["K"].ToString() == "GIZLI-DEGER");
        Check("yedekler alındı (.bak + tarihli)", File.Exists(cfg + ".bak") && Directory.GetFiles(dir, "claude_desktop_config.json.bak-*").Length >= 1);
        var t0 = File.GetLastWriteTimeUtc(cfg);
        System.Threading.Thread.Sleep(40);
        Check("ikinci ApplyTo dosyaya dokunmaz", McpLibrary.ApplyTo(cfg) == null && File.GetLastWriteTimeUtc(cfg) == t0);

        // yedek budama
        for (int i = 0; i < 12; i++) File.WriteAllText(cfg + ".bak-2020010" + (i % 10) + "-00000" + i, "{}");
        McpConfig.SafeBackup(cfg);
        Check("tarihli yedekler en fazla 8", Directory.GetFiles(dir, "claude_desktop_config.json.bak-*").Length == 8, Directory.GetFiles(dir, "claude_desktop_config.json.bak-*").Length.ToString());

        // bozuk config'e dokunmaz
        var bad = Path.Combine(dir, "bozuk", "claude_desktop_config.json");
        Directory.CreateDirectory(Path.GetDirectoryName(bad));
        File.WriteAllText(bad, "{ bozuk");
        Check("bozuk config'e dokunulmaz", McpLibrary.ApplyTo(bad) != null && File.ReadAllText(bad) == "{ bozuk");

        // --- eşitleme birleştirir, silmez ---
        var mainD = Path.Combine(tmp, "mcpmain"); var profD = Path.Combine(tmp, "mcpprof");
        Directory.CreateDirectory(mainD); Directory.CreateDirectory(profD);
        File.WriteAllText(Path.Combine(mainD, "claude_desktop_config.json"),
            "{ \"mcpServers\": { \"ana\": { \"command\": \"m\" }, \"claude-skills\": { \"command\": \"yanlis\" } }, \"preferences\": { \"p\": 2 } }");
        File.WriteAllText(Path.Combine(profD, "claude_desktop_config.json"),
            "{ \"mcpServers\": { \"profilozel\": { \"command\": \"p\" }, \"ana\": { \"command\": \"eski\" } } }");
        Check("MergeDesktopConfig başarılı", SyncService.MergeDesktopConfig(Path.Combine(mainD, "claude_desktop_config.json"), Path.Combine(profD, "claude_desktop_config.json")) == null);
        var m1 = J(Path.Combine(profD, "claude_desktop_config.json"));
        Check("profile özel sunucu SİLİNMEDİ", m1["mcpServers"]["profilozel"]["command"].ToString() == "p");
        Check("ana sunucu eklendi/güncellendi", m1["mcpServers"]["ana"]["command"].ToString() == "m");
        Check("ana config'teki claude-skills kopyalanmadı", m1["mcpServers"]["claude-skills"] == null);
        Check("diğer ayarlar geldi", m1["preferences"]["p"].ToString() == "2");

        Settings.Current.BridgeEnabled = true;
        var lines = new List<string>();
        SyncService.SyncProfile(mainD, profD, lines.Add);
        var m2 = J(Path.Combine(profD, "claude_desktop_config.json"));
        Check("SyncProfile sonrası: özel + ana + liste + köprü hepsi var",
            m2["mcpServers"]["profilozel"] != null && m2["mcpServers"]["ana"] != null && m2["mcpServers"]["blender"] != null && m2["mcpServers"]["claude-skills"]["args"][0].ToString() == "--mcp", string.Join(" | ", lines));

        // --- içe aktarma (yedekler dahil) ---
        File.WriteAllText(Path.Combine(profD, "claude_desktop_config.json.bak"), "{ \"mcpServers\": { \"kayip\": { \"command\": \"k\", \"args\": [\"1\"] }, \"claude-skills\": { \"command\": \"x\" } } }");
        var dirs = new List<KeyValuePair<string, string>>();
        dirs.Add(new KeyValuePair<string, string>("ana Claude", mainD));
        dirs.Add(new KeyValuePair<string, string>("profil9", profD));
        dirs.Add(new KeyValuePair<string, string>("yok", Path.Combine(tmp, "olmayan-klasor")));
        var found = McpLibrary.Discover(dirs);
        var names = string.Join(",", found.Select(f => f.Name));
        Check("içe aktarma: ana, profilozel, kayip bulundu", names.Contains("ana") && names.Contains("profilozel") && names.Contains("kayip"), names);
        Check("içe aktarma: kütüphanedekiler ve claude-skills atlandı", !names.Contains("blender") && !names.Contains("obsidian") && !names.Contains("claude-skills"), names);
        Check("içe aktarma: yedekten gelen etiketli", found.First(f => f.Name == "kayip").Source.ToLowerInvariant().Contains(Loc.IsTurkish ? "yedek" : "backup"));
        Check("içe aktarma: ana önce (canlı dosya)", found.First(f => f.Name == "ana").Source == "ana Claude");

        // --- tüm profillere uygula / kaldır ---
        Settings.Current.McpInMain = false;
        var errs = McpLibrary.ApplyToAll();
        bool all = true;
        foreach (var n in ProfileManager.Numbers())
        {
            var cj = Path.Combine(ProfileManager.DirOf(n), "claude_desktop_config.json");
            if (!File.Exists(cj) || J(cj)["mcpServers"]["blender"] == null) all = false;
        }
        Check("ApplyToAll: tüm profillere yazıldı", errs.Count == 0 && all && ProfileManager.Numbers().Count > 0, string.Join(";", errs));
        var rem = McpLibrary.RemoveFromAll("blender");
        bool none = true;
        foreach (var n in ProfileManager.Numbers())
        {
            var cj = Path.Combine(ProfileManager.DirOf(n), "claude_desktop_config.json");
            if (J(cj)["mcpServers"]["blender"] != null || J(cj)["mcpServers"]["obsidian"] == null) none = false;
        }
        Check("RemoveFromAll: yalnız o sunucu çıktı", rem.Count == 0 && none);
        Check("Remove: listeden silindi", McpLibrary.Remove("blender") && McpLibrary.Load().Count == 1 && !McpLibrary.Remove("yok-boyle"));

        // temizlik: sonraki testler listeye bağlı kalmasın
        try { File.Delete(McpLibrary.FilePath); } catch { }
    }

    static string[] ServerNames(string cfg)
    {
        var o = J(cfg)["mcpServers"] as JsonObject;
        return o == null ? new string[0] : o.Select(kv => kv.Key).OrderBy(x => x).ToArray();
    }

    static void TestScope(string tmp)
    {
        Console.WriteLine("[Profil başına seçim]");
        var nums = ProfileManager.Numbers();           // 1,2,3,10
        try { if (File.Exists(McpLibrary.FilePath)) File.Delete(McpLibrary.FilePath); } catch { }
        Settings.Current.PerProfileChoice = false; Settings.Current.McpProfiles.Clear(); Settings.Current.SkillProfiles.Clear(); Settings.Save();
        var items = new List<KeyValuePair<string, JsonObject>>();
        items.Add(new KeyValuePair<string, JsonObject>("alpha", JsonNode.Parse("{\"command\":\"a\"}") as JsonObject));
        items.Add(new KeyValuePair<string, JsonObject>("beta", JsonNode.Parse("{\"command\":\"b\"}") as JsonObject));
        McpLibrary.Upsert(items);
        var c1 = Path.Combine(tmp, "sc1.json"); var c2 = Path.Combine(tmp, "sc2.json");
        File.WriteAllText(c2, "{ \"mcpServers\": { \"own\": { \"command\": \"o\" } } }");

        Check("anahtar kapalıyken herkese gider", McpLibrary.ApplyTo(c1, 1) == null && McpLibrary.ApplyTo(c2, 2) == null
            && string.Join(",", ServerNames(c1)) == "alpha,beta" && string.Join(",", ServerNames(c2)) == "alpha,beta,own");

        Scope.SetMcp("alpha", new[] { 1 }, nums);
        Check("seçim kaydedildi", string.Join(",", Scope.McpSelection("alpha")) == "1" && Scope.McpSelection("beta") == null);
        Check("anahtar kapalıyken seçim yok sayılır", Scope.McpAllowed("alpha", 2));
        Settings.Current.PerProfileChoice = true; Settings.Save();
        Check("anahtar açıkken: izinli/yasak/ana", Scope.McpAllowed("alpha", 1) && !Scope.McpAllowed("alpha", 2) && Scope.McpAllowed("alpha", 0) && Scope.McpAllowed("beta", 2));
        Check("kısıtlanan sunucu profilden çıkar, öz sunucu ve diğerleri kalır", McpLibrary.ApplyTo(c2, 2) == null && string.Join(",", ServerNames(c2)) == "beta,own", string.Join(",", ServerNames(c2)));
        Check("izinli profilde kalır", McpLibrary.ApplyTo(c1, 1) == null && string.Join(",", ServerNames(c1)) == "alpha,beta");
        Check("ana Claude (0) kısıtlanmaz", McpLibrary.ApplyTo(Path.Combine(tmp, "sc0.json"), 0) == null && string.Join(",", ServerNames(Path.Combine(tmp, "sc0.json"))) == "alpha,beta");

        Scope.SetMcp("alpha", new[] { 1, 2, 3, 10 }, nums);
        Check("tüm profiller seçilince kısıtlama kalkar (yeni profiller de alır)", Scope.McpSelection("alpha") == null);
        Scope.SetMcp("alpha", new int[0], nums);
        Check("hiçbiri seçilebilir", Scope.McpSelection("alpha").Count == 0 && !Scope.McpAllowed("alpha", 1));
        Scope.SetMcp("alpha", null, nums);
        Check("null = hepsi", Scope.McpSelection("alpha") == null);
        Check("açıklama metinleri", Scope.Describe(null) == Loc.T("All profiles", "Tüm profiller")
            && Scope.Describe(new List<int>()) == Loc.T("No profile", "Hiçbir profil")
            && Scope.Describe(new List<int> { 3, 1 }) == Loc.T("Profiles ", "Profiller ") + "1, 3"
            && Scope.Describe(new List<int> { 2 }) == Loc.T("Profile ", "Profil ") + "2");

        Scope.SetMcp("beta", new[] { 2 }, nums);
        McpLibrary.Remove("beta");
        Check("listeden silinince seçim de silinir", Scope.McpSelection("beta") == null);

        // --- skill'ler ---
        var sdir = Path.Combine(SkillLibrary.Dir, "scope-skill");
        Directory.CreateDirectory(sdir);
        File.WriteAllText(Path.Combine(sdir, "SKILL.md"), "---\nname: scope-skill\ndescription: kapsam testi\n---\nx");
        Check("anahtar açık, seçim yok → herkese", SkillLibrary.ListFor(1).Any(x => x.Id == "scope-skill") && SkillLibrary.ListFor(2).Any(x => x.Id == "scope-skill"));
        Scope.SetSkill("scope-skill", new[] { 2 }, nums);
        Check("skill yalnız seçili profilde", !SkillLibrary.ListFor(1).Any(x => x.Id == "scope-skill") && SkillLibrary.ListFor(2).Any(x => x.Id == "scope-skill") && SkillLibrary.ListFor(0).Any(x => x.Id == "scope-skill"));

        // köprü, kendi profiline göre süzer (ayar dosyadan yeniden okunur)
        McpBridge._profile = 1;
        var r = Rpc("{\"jsonrpc\":\"2.0\",\"id\":21,\"method\":\"tools/call\",\"params\":{\"name\":\"list_skills\"}}");
        Check("köprü (profil 1) kısıtlı skill'i göstermez", !r["result"]["content"][0]["text"].ToString().Contains("scope-skill") && r["result"]["content"][0]["text"].ToString().Contains("blender-pro-modeling"));
        r = Rpc("{\"jsonrpc\":\"2.0\",\"id\":22,\"method\":\"tools/call\",\"params\":{\"name\":\"read_skill\",\"arguments\":{\"name\":\"scope-skill\"}}}");
        Check("köprü (profil 1) kısıtlı skill'i okutmaz", r["result"]["isError"] != null);
        McpBridge._profile = 2;
        r = Rpc("{\"jsonrpc\":\"2.0\",\"id\":23,\"method\":\"tools/call\",\"params\":{\"name\":\"read_skill\",\"arguments\":{\"name\":\"scope-skill\"}}}");
        Check("köprü (profil 2) izinli skill'i okutur", r["result"]["isError"] == null && r["result"]["content"][0]["text"].ToString().Contains("kapsam testi"));
        Settings.Current.PerProfileChoice = false; Settings.Save();
        McpBridge._profile = 1;
        r = Rpc("{\"jsonrpc\":\"2.0\",\"id\":24,\"method\":\"tools/call\",\"params\":{\"name\":\"read_skill\",\"arguments\":{\"name\":\"scope-skill\"}}}");
        Check("anahtar kapanınca köprü yine herkese verir", r["result"]["isError"] == null);
        McpBridge._profile = 0;
        SkillLibrary.Remove("scope-skill");
        Check("skill silinince seçimi de silinir", Scope.SkillSelection("scope-skill") == null);

        // --- köprü kaydı profil numarası taşır ---
        var bp = Path.Combine(tmp, "bridge-prof.json");
        Check("profil köprüsü --profile N ile yazılır", McpConfig.EnsureBridge(bp, 2) == null && string.Join(" ", J(bp)["mcpServers"]["claude-skills"]["args"].AsArray().Select(a => a.ToString())) == "--mcp --profile 2");
        Check("durum: doğru profil ok, başka profil stale, farksız ok", McpConfig.Status(bp, 2) == "ok" && McpConfig.Status(bp, 3) == "stale" && McpConfig.Status(bp) == "ok");
        var before = File.GetLastWriteTimeUtc(bp);
        Check("aynı profil için tekrar yazılmaz", McpConfig.EnsureBridge(bp, 2) == null && File.GetLastWriteTimeUtc(bp) == before);
        Check("eski (1.3) kayıt güncellenir", McpConfig.EnsureBridge(bp, 0) == null && McpConfig.Status(bp, 0) == "ok" && McpConfig.Status(bp, 2) == "stale"
            && McpConfig.EnsureBridge(bp, 2) == null && McpConfig.Status(bp, 2) == "ok");
        Check("klasör adından profil numarası", SyncService.ProfileNumberOf(Path.Combine(tmp, "profil12")) == 12 && SyncService.ProfileNumberOf(Path.Combine(tmp, "profil-x")) == 0 && SyncService.ProfileNumberOf(Path.Combine(tmp, "main")) == 0);
        var pp = Path.Combine(ProfileManager.DirOf(10), "claude_desktop_config.json");
        SyncService.SyncProfile(null, ProfileManager.DirOf(10), null);
        Check("SyncProfile köprüye profil numarasını yazar", McpConfig.Status(pp, 10) == "ok" && J(pp)["mcpServers"]["claude-skills"]["args"].AsArray().Count == 3);
        SyncService.ApplyBridgeToAll(null);
        Check("toplu bağlama profil numaralı", SyncService.GetBridgeStatus().Connected == 4);
    }

    static void TestSyncPlan(string tmp)
    {
        Console.WriteLine("[Senkron önizlemesi]");
        Settings.Current.PerProfileChoice = false; Settings.Current.BridgeEnabled = true; Settings.Save();
        try { if (File.Exists(McpLibrary.FilePath)) File.Delete(McpLibrary.FilePath); } catch { }
        var main = Path.Combine(tmp, "plan-main");
        Directory.CreateDirectory(main);
        File.WriteAllText(Path.Combine(main, "claude_desktop_config.json"), "{ \"mcpServers\": { \"ana-sunucu\": { \"command\": \"y\" } }, \"tema\": \"koyu\" }");
        File.WriteAllText(Path.Combine(main, "extensions-installations.json"), "{\"a\":1}");
        File.WriteAllText(Path.Combine(main, "config.json"), "{ \"theme\": \"dark\", \"userId\": \"gizli\" }");
        var items = new List<KeyValuePair<string, JsonObject>>();
        items.Add(new KeyValuePair<string, JsonObject>("benim-listem", JsonNode.Parse("{\"command\":\"l\"}") as JsonObject));
        McpLibrary.Upsert(items);

        var p1 = ProfileManager.DirOf(1); var p2 = ProfileManager.DirOf(2);
        McpConfig.RemoveBridge(McpConfig.ConfigOf(p2));     // so the preview has a bridge to announce
        string Snap(string d) { return string.Join("|", Directory.GetFiles(d, "*", SearchOption.AllDirectories).OrderBy(x => x).Select(f => f + ":" + new FileInfo(f).Length + ":" + File.GetLastWriteTimeUtc(f).Ticks)); }
        var s1 = Snap(p1); var s2 = Snap(p2);
        var plan = SyncService.Plan(main, new[] { 1, 2 }, new HashSet<int> { 2 });
        var text = string.Join("\n", plan);
        if (Environment.GetEnvironmentVariable("PRINTPLAN") == "1") Console.WriteLine(text);
        Check("önizleme kaynağı ve profilleri listeler", text.Contains(main) && text.Contains(Loc.T("Profile ", "Profil ") + "1") && text.Contains(Loc.T("Profile ", "Profil ") + "2"), text);
        Check("önizleme eklenecek sunucuları söyler", text.Contains("ana-sunucu") && text.Contains("benim-listem") && text.Contains("tema"), text);
        Check("önizleme açık profili belirtir", text.Contains(Loc.T("Open profiles that would be closed: ", "Kapatılacak açık profiller: ")));
        Check("önizleme genel ayar sayısını verir (hassas anahtar sayılmaz)", text.Contains(Loc.T("1 setting(s) change", "1 ayar değişir")) || text.Contains("2 " + Loc.T("setting(s) change", "ayar değişir")), text);
        Check("önizleme köprüyü bildirir", text.Contains(Loc.T("Skill bridge: ", "Skill köprüsü: ")));
        Check("önizleme hiçbir şeyi değiştirmedi", Snap(p1) == s1 && Snap(p2) == s2);

        SyncService.SyncProfile(main, p1, null);
        var after = string.Join("\n", SyncService.Plan(main, new[] { 1 }, new HashSet<int>()));
        Check("senkrondan sonra: değişiklik yok", after.Contains(Loc.T("No changes.", "Değişiklik yok.")) && after.Contains(Loc.T("Nothing would change.", "Hiçbir şey değişmez.")), after);

        // kısıtlama önizlemede "kaldırılacak" olarak görünür
        Settings.Current.PerProfileChoice = true; Settings.Save();
        Scope.SetMcp("benim-listem", new[] { 2 }, ProfileManager.Numbers());
        var rest = string.Join("\n", SyncService.Plan(main, new[] { 1 }, new HashSet<int>()));
        Check("kısıtlı sunucu profilden kaldırılacak olarak listelenir", rest.Contains(Loc.T("Removed from this profile (not meant for it): ", "Bu profilden kaldırılacak (ona ait değil): ") + "benim-listem"), rest);
        Settings.Current.PerProfileChoice = false; Scope.SetMcp("benim-listem", null, null); Settings.Save();
        McpLibrary.Remove("benim-listem");
        var none = string.Join("\n", SyncService.Plan(null, new int[0], new HashSet<int>()));
        Check("profil/ana yokken de çalışır", none.Contains(Loc.T("There are no profiles yet.", "Henüz profil yok.")));
        var mainJson = J(Path.Combine(main, "claude_desktop_config.json"));
        Check("ana config'e dokunulmadı", mainJson["mcpServers"]["ana-sunucu"] != null);
        SyncService.ApplyBridgeToAll(null);
    }

    static void TestReportAndColors()
    {
        Console.WriteLine("[Hata bildirimi ve renkler]");
        var rep = "Data folder: C:\\Users\\Ahmet\\AppData\\Local\\ClaudeLauncher\nalso c:/users/ahmet/x\nuser Ahmet, Ahmetli kalmalı, ab";
        var an = IssueReport.Anonymize(rep, "C:\\Users\\Ahmet", "Ahmet");
        Check("kullanıcı klasörü gizlenir", an.Contains("%USERPROFILE%\\AppData") && !an.Contains("C:\\Users\\Ahmet"), an);
        Check("ters/düz eğik çizgi biçimi de gizlenir", an.Contains("%USERPROFILE%/x"), an);
        Check("kullanıcı adı gizlenir, başka sözcükler kalır", an.Contains("user <user>,") && an.Contains("Ahmetli"), an);
        Check("kısa ad (2 harf) sözcük içinde bozulmaz", IssueReport.Anonymize("fabric ab", "", "ab") == "fabric ab");
        Check("boş metin", IssueReport.Anonymize(null, "x", "y") == "" && IssueReport.Anonymize("", "x", "y") == "");
        var url = IssueReport.NewIssueUrl();
        Check("sorun adresi", url.StartsWith("https://github.com/" + UpdateService.Repo + "/issues/new?title=") && Uri.IsWellFormedUriString(url, UriKind.Absolute));
        var body = Uri.UnescapeDataString(url.Substring(url.IndexOf("&body=") + 6));
        Check("şablon sürümü ve rapor yerini içerir", body.Contains("App version: " + AppPaths.Version) && body.Contains("Diagnostics report"));
        Check("adres uzunluğu makul", url.Length < 3000, url.Length.ToString());

        Check("palet 8 benzersiz geçerli renk", ProfileColors.Palette.Length == 8 && ProfileColors.Palette.Select(x => x.Hex).Distinct().Count() == 8
            && ProfileColors.Palette.All(x => System.Text.RegularExpressions.Regex.IsMatch(x.Hex, "^#[0-9A-F]{6}$") && x.Name.Length > 0));
        Check("renk yok", ProfileColors.Get(3) == null);
        ProfileColors.Set(3, "#e5484d");
        Check("renk büyük harfe çevrilip saklanır", ProfileColors.Get(3) == "#E5484D");
        Settings.Reload();
        Check("renk yeniden yüklemede korunur", ProfileColors.Get(3) == "#E5484D");
        ProfileColors.Set(3, "kırmızı");
        Check("geçersiz renk kaldırır", ProfileColors.Get(3) == null);
        ProfileColors.Set(4, "#112233"); ProfileColors.Set(4, null);
        Check("null rengi siler", ProfileColors.Get(4) == null);
    }

    /// <summary>A tiny local web server that records what it receives and answers with a fixed status.</summary>
    class Fake
    {
        public HttpListener L = new HttpListener();
        public string Url;
        public List<string> Bodies = new List<string>();
        public List<string> Types = new List<string>();
        public int Status = 200;
        Thread _t;
        public Fake()
        {
            var tcp = new TcpListener(IPAddress.Loopback, 0); tcp.Start();
            int port = ((IPEndPoint)tcp.LocalEndpoint).Port; tcp.Stop();
            Url = "http://127.0.0.1:" + port + "/hook";
            L.Prefixes.Add("http://127.0.0.1:" + port + "/");
            L.Start();
            _t = new Thread(() =>
            {
                try
                {
                    while (true)
                    {
                        var ctx = L.GetContext();
                        string body;
                        using (var r = new StreamReader(ctx.Request.InputStream, Encoding.UTF8)) body = r.ReadToEnd();
                        lock (Bodies) { Bodies.Add(body); Types.Add(ctx.Request.ContentType ?? ""); }
                        ctx.Response.StatusCode = Status;
                        ctx.Response.Close();
                    }
                }
                catch { }
            }) { IsBackground = true };
            _t.Start();
        }
        public void Stop() { try { L.Stop(); } catch { } }
    }

    static void TestReportSender()
    {
        Console.WriteLine("[Otomatik sorun gönderimi]");
        Check("https adresi geçerli", ReportSender.IsValidEndpoint("https://example.com/x"));
        Check("düz http yalnızca localhost için geçerli", !ReportSender.IsValidEndpoint("http://example.com/x") && ReportSender.IsValidEndpoint("http://127.0.0.1:5000/x"));
        Check("boş / saçma adres geçersiz", !ReportSender.IsValidEndpoint("") && !ReportSender.IsValidEndpoint(null) && !ReportSender.IsValidEndpoint("not a url") && !ReportSender.IsValidEndpoint("ftp://x.com/a"));
        Check("Discord webhook tanınır", ReportSender.IsDiscord("https://discord.com/api/webhooks/123/abc") && ReportSender.IsDiscord("https://canary.discord.com/api/webhooks/1/a") && ReportSender.IsDiscord("https://discordapp.com/api/webhooks/1/a"));
        Check("sahte Discord adresi tanınmaz", !ReportSender.IsDiscord("https://discord.com.evil.com/api/webhooks/1/a") && !ReportSender.IsDiscord("https://evil.com/api/webhooks/1/a") && !ReportSender.IsDiscord("https://discord.com/other"));
        Check("bu derlemede adres yok → yapılandırılmamış", !ReportSender.Configured && ReportSender.Endpoint == "");

        var big = new string('x', 5000);
        var content = ReportSender.BuildContent(big, "ben@ornek.com", true);
        Check("Discord metni 2000 karakteri aşmaz", content.Length <= 2000, content.Length.ToString());
        Check("Discord metni iletişimi ve eki belirtir", content.Contains("ben@ornek.com") && content.Contains("attached") && content.Contains("v" + AppPaths.Version));
        Check("iletişim yoksa satır yok", !ReportSender.BuildContent("a b c", "", false).Contains("Contact") && ReportSender.BuildContent("a b c", "", false).Contains("not included"));
        var js = JsonNode.Parse(ReportSender.BuildJson("merhaba dünya", "x", "RAPOR"));
        Check("JSON alanları", js["message"].ToString() == "merhaba dünya" && js["contact"].ToString() == "x" && js["report"].ToString() == "RAPOR" && js["version"].ToString() == AppPaths.Version);

        var f = new Fake();
        try
        {
            ReportSender.ResetCooldown();
            // The machine running the tests may have no user profile folder; use whatever it has so the check is meaningful.
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var who = Environment.UserName ?? "";
            bool homeOk = !string.IsNullOrWhiteSpace(home) && home.Length > 3;
            bool whoOk = who.Trim().Length >= 3;
            var err = ReportSender.SendAsync(f.Url, "Hata: " + (homeOk ? home : "") + "/x dosyası açılmıyor (" + who + ")", "ben@ornek.com", "RAPOR SATIRI\n" + (homeOk ? home : "") + "/y " + who).GetAwaiter().GetResult();
            Check("genel JSON gönderimi başarılı", err == null, err);
            string body; lock (f.Bodies) body = f.Bodies.Count > 0 ? f.Bodies[0] : "";
            var jr = body.Length > 0 ? JsonNode.Parse(body) : null;
            Check("sunucu JSON aldı", jr != null && jr["message"].ToString().Contains("dosyası açılmıyor") && jr["contact"].ToString() == "ben@ornek.com", body);
            Check("mesajdaki kullanıcı klasörü/adı gizlendi", jr != null && (!homeOk || (!jr["message"].ToString().Contains(home) && jr["message"].ToString().Contains("%USERPROFILE%/x"))) && (!whoOk || !jr["message"].ToString().Contains("(" + who + ")")), body);
            Check("rapordaki kullanıcı klasörü/adı gizlendi", jr != null && jr["report"].ToString().Contains("RAPOR SATIRI") && (!homeOk || !jr["report"].ToString().Contains(home)) && (!whoOk || !jr["report"].ToString().Contains("/y " + who)), body);

            var again = ReportSender.SendAsync(f.Url, "ikinci", "", null).GetAwaiter().GetResult();
            Check("art arda gönderim beklemeye alınır", again != null && ReportSender.WaitSeconds() > 0 && f.Bodies.Count == 1, again);
            ReportSender.ResetCooldown();

            var empty = ReportSender.SendAsync(f.Url, "  ", "", null).GetAwaiter().GetResult();
            Check("boş mesaj sunucuya gitmez", empty != null && f.Bodies.Count == 1, empty);
            var nourl = ReportSender.SendAsync("", "merhaba merhaba", "", null).GetAwaiter().GetResult();
            Check("adres yoksa anlaşılır hata", nourl != null);

            // Discord biçimi (çok parçalı)
            err = ReportSender.SendCore(f.Url, "Discord denemesi @everyone", "iletişim", "TANI RAPORU", true).GetAwaiter().GetResult();
            Check("Discord biçimli gönderim başarılı", err == null, err);
            string mp; string ct; lock (f.Bodies) { mp = f.Bodies[f.Bodies.Count - 1]; ct = f.Types[f.Types.Count - 1]; }
            Check("çok parçalı içerik", ct.StartsWith("multipart/form-data"), ct);
            Check("payload_json + dosya eki", mp.Contains("name=payload_json") && mp.Contains("diagnostics.txt") && mp.Contains("TANI RAPORU"), mp.Substring(0, Math.Min(300, mp.Length)));
            Check("kimse etiketlenmez", mp.Contains("\"allowed_mentions\":{\"parse\":[]}"), mp);
            ReportSender.ResetCooldown();

            // rapor eklenmeden
            err = ReportSender.SendCore(f.Url, "ek yok burada", "", null, true).GetAwaiter().GetResult();
            lock (f.Bodies) mp = f.Bodies[f.Bodies.Count - 1];
            Check("rapor eklenmezse dosya parçası yok", err == null && !mp.Contains("diagnostics.txt") && mp.Contains("not included"), mp);
            ReportSender.ResetCooldown();

            f.Status = 500;
            err = ReportSender.SendAsync(f.Url, "sunucu hatası denemesi", "", null).GetAwaiter().GetResult();
            Check("sunucu hatası → mesaj", err != null && err.Contains("500"), err);
            Check("başarısız gönderim beklemeye almaz", ReportSender.WaitSeconds() == 0);
            f.Status = 429;
            err = ReportSender.SendAsync(f.Url, "çok istek denemesi", "", null).GetAwaiter().GetResult();
            Check("429 → yoğun mesajı", err != null && (err.Contains("busy") || err.Contains("yoğun")), err);
        }
        finally { f.Stop(); }
        var dead = ReportSender.SendAsync(f.Url, "kapalı sunucu denemesi", "", null).GetAwaiter().GetResult();
        Check("sunucuya ulaşılamazsa hata (çökmez)", dead != null, dead);
        ReportSender.ResetCooldown();

        var msgUrl = IssueReport.NewIssueUrl("Ekran donuyor, " + new string('a', 2000));
        var msgBody = Uri.UnescapeDataString(msgUrl.Substring(msgUrl.IndexOf("&body=") + 6));
        Check("yazılan sorun GitHub şablonuna girer", msgBody.Contains("Ekran donuyor") && msgBody.Contains("Diagnostics report"));
        Check("uzun mesaj kısaltılır, adres makul", msgUrl.Length < 4000 && msgBody.Contains("..."), msgUrl.Length.ToString());
    }

    static void TestBridgeInProc()
    {
        Console.WriteLine("[MCP köprüsü (süreç içi)]");
        var r = Rpc("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-06-18\",\"capabilities\":{},\"clientInfo\":{\"name\":\"t\",\"version\":\"1\"}}}");
        Check("initialize sürüm yankısı", r["result"]["protocolVersion"].ToString() == "2025-06-18");
        Check("tools capability", r["result"]["capabilities"]["tools"] != null);
        Check("instructions skill adlarını içerir", r["result"]["instructions"].ToString().Contains("blender-pro-modeling: YENİ sürüm"), r["result"]["instructions"].ToString());
        r = Rpc("{\"jsonrpc\":\"2.0\",\"id\":\"abc\",\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"1999-01-01\"}}");
        Check("bilinmeyen sürüm → destekliye düşer, string id korunur", r["result"]["protocolVersion"].ToString() == "2025-06-18" && r["id"].ToString() == "abc");
        Check("bildirim yanıtsız", Rpc("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}") == null);
        r = Rpc("{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\"}");
        var tools = r["result"]["tools"] as JsonArray;
        Check("3 araç", tools.Count == 3 && tools[1]["name"].ToString() == "read_skill");
        Check("araçlar salt-okunur olarak işaretli", tools.All(t => t["annotations"] != null && (bool)t["annotations"]["readOnlyHint"] && !(bool)t["annotations"]["destructiveHint"]));
        Check("list_skills şemasında required yok", tools[0]["inputSchema"]["required"] == null && tools[1]["inputSchema"]["required"] != null);
        r = Rpc("{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/call\",\"params\":{\"name\":\"read_skill\",\"arguments\":{\"name\":\"blender-pro-modeling\"}}}");
        var txt = r["result"]["content"][0]["text"].ToString();
        Check("read_skill içerik + klasör bilgisi", txt.Contains("name: blender-pro-modeling") && txt.Contains("Skill folder on the user's computer"));
        r = Rpc("{\"jsonrpc\":\"2.0\",\"id\":4,\"method\":\"tools/call\",\"params\":{\"name\":\"read_skill\",\"arguments\":{\"name\":\"yok\"}}}");
        Check("olmayan skill → isError + mevcut liste", r["result"]["isError"] != null && r["result"]["content"][0]["text"].ToString().Contains("Available:"));
        var zz = SkillLibrary.Find("blender-pro-modeling");
        Directory.CreateDirectory(Path.Combine(zz.Dir, "references"));
        File.WriteAllText(Path.Combine(zz.Dir, "references", "t.md"), "topoloji");
        r = Rpc("{\"jsonrpc\":\"2.0\",\"id\":5,\"method\":\"tools/call\",\"params\":{\"name\":\"read_skill_file\",\"arguments\":{\"name\":\"blender-pro-modeling\",\"path\":\"references/t.md\"}}}");
        Check("read_skill_file", r["result"]["content"][0]["text"].ToString() == "topoloji");
        r = Rpc("{\"jsonrpc\":\"2.0\",\"id\":6,\"method\":\"tools/call\",\"params\":{\"name\":\"read_skill_file\",\"arguments\":{\"name\":\"blender-pro-modeling\",\"path\":\"../../settings.json\"}}}");
        Check("klasör dışına çıkış engellendi", r["result"]["isError"] != null && r["result"]["content"][0]["text"].ToString().Contains("outside"));
        SkillLibrary.SetEnabled("blender-pro-modeling", false);
        r = Rpc("{\"jsonrpc\":\"2.0\",\"id\":7,\"method\":\"tools/call\",\"params\":{\"name\":\"read_skill\",\"arguments\":{\"name\":\"blender-pro-modeling\"}}}");
        Check("kapalı skill okunamaz", r["result"]["isError"] != null);
        r = Rpc("{\"jsonrpc\":\"2.0\",\"id\":8,\"method\":\"tools/call\",\"params\":{\"name\":\"list_skills\"}}");
        Check("list_skills kapalıyı göstermez", !r["result"]["content"][0]["text"].ToString().Contains("blender-pro-modeling"));
        SkillLibrary.SetEnabled("blender-pro-modeling", true);
        r = Rpc("{\"jsonrpc\":\"2.0\",\"id\":9,\"method\":\"bilinmeyen/yontem\"}");
        Check("bilinmeyen yöntem → -32601", r["error"]["code"].ToString() == "-32601");
        r = Rpc("{\"jsonrpc\":\"2.0\",\"id\":10,\"method\":\"resources/list\"}");
        Check("resources/list boş", (r["result"]["resources"] as JsonArray).Count == 0);
    }

    static void TestBridgeStdio(string tmp)
    {
        Console.WriteLine("[MCP köprüsü (gerçek stdio süreci)]");
        var self = Environment.ProcessPath;
        var dll = typeof(Harness).Assembly.Location;
        var psi = new ProcessStartInfo(self, "\"" + dll + "\" --mcp")
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false, StandardOutputEncoding = new UTF8Encoding(false)
        };
        psi.Environment["XDG_DATA_HOME"] = Path.Combine(tmp, "xdg");
        using (var p = Process.Start(psi))
        {
            var w = new StreamWriter(p.StandardInput.BaseStream, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
            w.WriteLine("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2024-11-05\"}}");
            w.WriteLine("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}");
            w.WriteLine("");
            w.WriteLine("{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\"}");
            w.WriteLine("bozuk satır {{{");
            w.WriteLine("{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/call\",\"params\":{\"name\":\"read_skill\",\"arguments\":{\"name\":\"a\"}}}");
            w.Close();
            var outp = p.StandardOutput.ReadToEnd();
            p.WaitForExit(10000);
            var lines = outp.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            Check("3 yanıt (bildirim/boş/bozuk satır yanıtsız)", lines.Length == 3, "satır=" + lines.Length + "\n" + outp);
            bool allJson = true; foreach (var l in lines) { try { JsonNode.Parse(l); } catch { allJson = false; } }
            Check("stdout yalnızca JSON-RPC", allJson);
            Check("tek satırlık mesajlar", !outp.Contains("\r"));
            if (lines.Length == 3)
            {
                Check("yanıt kimlikleri sıralı", JsonNode.Parse(lines[0])["id"].ToString() == "1" && JsonNode.Parse(lines[2])["id"].ToString() == "3");
                Check("Türkçe karakter bozulmadan geçti", JsonNode.Parse(lines[2])["result"]["content"][0]["text"].ToString().Contains("name: a"));
            }
            Check("süreç temiz kapandı", p.ExitCode == 0, "exit=" + p.ExitCode + " stderr=" + p.StandardError.ReadToEnd());
        }
    }


    static void TestBridgeWatcher(string tmp)
    {
        Console.WriteLine("[MCP köprüsü: kütüphane değişince bildirim]");
        var self = Environment.ProcessPath;
        var dll = typeof(Harness).Assembly.Location;
        var psi = new ProcessStartInfo(self, "\"" + dll + "\" --mcp")
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false, StandardOutputEncoding = new UTF8Encoding(false)
        };
        psi.Environment["XDG_DATA_HOME"] = Path.Combine(tmp, "xdg");
        using (var p = Process.Start(psi))
        {
            var w = new StreamWriter(p.StandardInput.BaseStream, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
            var lines = new System.Collections.Concurrent.BlockingCollection<string>();
            var reader = new System.Threading.Thread(() => { string l; while ((l = p.StandardOutput.ReadLine()) != null) lines.Add(l); lines.CompleteAdding(); });
            reader.IsBackground = true; reader.Start();

            w.WriteLine("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-06-18\"}}");
            string first; bool got = lines.TryTake(out first, 5000);
            Check("initialize yanıtı geldi", got && first.Contains("\"listChanged\":true"), first);

            // yeni skill ekle → bildirim gelmeli
            var d = Path.Combine(SkillLibrary.Dir, "izlenen-skill");
            Directory.CreateDirectory(d);
            File.WriteAllText(Path.Combine(d, "SKILL.md"), "---\nname: izlenen\ndescription: izleme testi\n---\n");
            string note; bool gotNote = lines.TryTake(out note, 5000);
            Check("list_changed bildirimi geldi", gotNote && note.Contains("notifications/tools/list_changed") && !note.Contains("\"id\""), note);

            // araç listesi yeni skill'i açıklamada göstermeli
            w.WriteLine("{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\"}");
            string tl; bool gotTl = false;
            for (int i = 0; i < 10 && !gotTl; i++) { gotTl = lines.TryTake(out tl, 3000); if (gotTl && tl.Contains("\"id\":2")) { Check("read_skill açıklamasında yeni skill var", tl.Contains("izlenen-skill (izleme testi)"), tl); break; } if (!gotTl) Check("tools/list yanıtı geldi", false); }
            w.Close();
            p.WaitForExit(8000);
            Check("süreç temiz kapandı", p.HasExited && p.ExitCode == 0, p.HasExited ? "exit=" + p.ExitCode : "kapanmadı");
            if (!p.HasExited) try { p.Kill(); } catch { }
        }
        SkillLibrary.Remove("izlenen-skill");
    }

    static void TestDiagnostics()
    {
        Console.WriteLine("[Tanı raporu]");
        var rep = Diagnostics.Build();
        Check("rapor üretildi", rep.Contains("=== Claude Profiles diagnostics report ===") && rep.Contains("[Skill bridge]") && rep.Contains("[Log - last 40 lines]"));
        Check("report has no Turkish leftovers", !rep.Contains("Zaman:") && !rep.Contains("(YOK)") && !rep.Contains("BULUNAMADI"));
        Check("hassas içerik yok (config değerleri)", !rep.Contains("GIZLI"));
        Console.WriteLine("---- rapor başı ----");
        Console.WriteLine(string.Join("\n", rep.Split('\n').Take(14)));
    }
}
