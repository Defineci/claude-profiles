using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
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
        Check("junk install language is ignored", !Settings.ApplyInstallLanguage(inst, "de") && !Settings.ApplyInstallLanguage(inst, null) && !Settings.ApplyInstallLanguage(null, "tr"));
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
            "{ \"theme\": \"dark\", \"oauth:tokenCache\": \"GIZLI\", \"userId\": \"u1\", \"Email\": \"a@b.c\", \"locale\": \"tr\", \"nested\": {\"a\":1} }");
        File.WriteAllText(Path.Combine(prof, "config.json"), "{ \"mevcut\": 1, \"theme\": \"light\" }");
        File.WriteAllText(Path.Combine(main, "claude_desktop_config.json"), "{ \"mcpServers\": { \"ana\": { \"command\": \"y\" } } }");
        File.WriteAllText(Path.Combine(main, "extensions-installations.json"), "{}");
        Settings.Current.BridgeEnabled = true;
        var lines = new List<string>();
        SyncService.SyncProfile(main, prof, lines.Add);   // robocopy Linux'ta yok: hata yakalanmalı, devam etmeli
        var c = JsonNode.Parse(File.ReadAllText(Path.Combine(prof, "config.json"))) as JsonObject;
        Check("normal anahtarlar geçti", c["theme"].ToString() == "dark" && c["locale"].ToString() == "tr" && c["nested"]["a"].ToString() == "1");
        Check("hassas anahtarlar geçmedi", !c.ContainsKey("oauth:tokenCache") && !c.ContainsKey("userId") && !c.ContainsKey("Email"));
        Check("profildeki mevcut anahtar korundu", c["mevcut"].ToString() == "1");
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
