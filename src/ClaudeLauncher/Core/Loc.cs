using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace ClaudeLauncher.Core;

/// <summary>
/// Tiny runtime localization: every user-visible text is written in the code as Loc.T("English", "Türkçe").
/// English and Turkish live in the code itself. Every other language is a JSON file embedded in the exe
/// (Assets\Lang\xx.json: a list of {"en", "tr", "t"}); the pair (en, tr) is the key, so two buttons that
/// are both "Open" in English but different words in Turkish can be translated differently.
/// A text that has no translation falls back to English, so a missing entry never breaks the app.
/// </summary>
public static class Loc
{
    public const string English = "en";
    public const string Turkish = "tr";

    public class Lang
    {
        public string Code;
        public string Native;   // the language's own name, shown in the language list
        public string Culture;  // tag for text rendering (picks the right Chinese/Japanese glyph shapes, hyphenation, …)
        public Lang(string code, string native, string culture) { Code = code; Native = native; Culture = culture; }
    }

    /// <summary>Languages the app can show, in the order of the Settings list.</summary>
    public static readonly Lang[] Languages =
    {
        new Lang("en", "English", "en-US"),
        new Lang("tr", "Türkçe", "tr-TR"),
        new Lang("es", "Español", "es-ES"),
        new Lang("de", "Deutsch", "de-DE"),
        new Lang("fr", "Français", "fr-FR"),
        new Lang("pt", "Português (Brasil)", "pt-BR"),
        new Lang("it", "Italiano", "it-IT"),
        new Lang("ru", "Русский", "ru-RU"),
        new Lang("ja", "日本語", "ja-JP"),
        new Lang("zh", "简体中文", "zh-CN"),
        new Lang("ko", "한국어", "ko-KR"),
    };

    /// <summary>The supported code for a stored value (any case, "pt-BR" → "pt"), or English when unknown.</summary>
    public static string Normalize(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return English;
        var c = code.Trim().ToLowerInvariant();
        int dash = c.IndexOfAny(new[] { '-', '_' });
        if (dash > 0) c = c.Substring(0, dash);
        foreach (var l in Languages) if (l.Code == c) return c;
        return English;
    }

    /// <summary>True when the text is exactly one of the supported language codes.</summary>
    public static bool IsSupported(string code)
    {
        if (string.IsNullOrEmpty(code)) return false;
        foreach (var l in Languages) if (l.Code == code) return true;
        return false;
    }

    /// <summary>Culture tag of a language (for the text-rendering language of the windows).</summary>
    public static string CultureTag(string code)
    {
        code = Normalize(code);
        foreach (var l in Languages) if (l.Code == code) return l.Culture;
        return "en-US";
    }

    public static string NativeName(string code)
    {
        code = Normalize(code);
        foreach (var l in Languages) if (l.Code == code) return l.Native;
        return "English";
    }

    public static string Language
    {
        get { return Normalize(Settings.Current.Language); }
    }

    public static bool IsTurkish { get { return Language == Turkish; } }

    public static string T(string en, string tr)
    {
        var l = Language;
        if (l == English) return en;
        if (l == Turkish) return tr;
        string t;
        return Table(l).TryGetValue((en, tr), out t) && !string.IsNullOrEmpty(t) ? t : en;
    }

    /// <summary>Like T, then string.Format with the arguments ({0}, {1}…). A damaged translation falls back to English.</summary>
    public static string F(string en, string tr, params object[] args)
    {
        var text = T(en, tr);
        try { return string.Format(text, args); }
        catch (FormatException) { return string.Format(en, args); }
    }

    // ---------------- translation files ----------------

    class Entry
    {
        public string En { get; set; }
        public string Tr { get; set; }
        public string T { get; set; }
    }

    static readonly object Gate = new object();
    static readonly Dictionary<string, Dictionary<(string, string), string>> Cache = new Dictionary<string, Dictionary<(string, string), string>>();

    static Dictionary<(string, string), string> Table(string code)
    {
        lock (Gate)
        {
            Dictionary<(string, string), string> t;
            if (!Cache.TryGetValue(code, out t)) Cache[code] = t = Load(code);
            return t;
        }
    }

    /// <summary>Reads the embedded file lang.xx.json. Returns an empty table on any problem (the text then stays English).</summary>
    public static Dictionary<(string, string), string> Load(string code)
    {
        var d = new Dictionary<(string, string), string>();
        try
        {
            using (var s = typeof(Loc).Assembly.GetManifestResourceStream("lang." + code + ".json"))
            {
                if (s == null) return d;
                string json;
                using (var r = new StreamReader(s, Encoding.UTF8)) json = r.ReadToEnd();
                var list = JsonSerializer.Deserialize<List<Entry>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (list != null)
                    foreach (var e in list)
                        if (e != null && e.En != null && e.Tr != null && !string.IsNullOrEmpty(e.T)) d[(e.En, e.Tr)] = e.T;
            }
        }
        catch (Exception ex) { try { Log.Write("language file " + code + " could not be read: " + ex.Message); } catch { } }
        return d;
    }

    /// <summary>How many translated texts a language has (0 = none / English / Turkish). Used by tests.</summary>
    public static int Count(string code)
    {
        return Table(Normalize(code)).Count;
    }
}
