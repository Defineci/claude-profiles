namespace ClaudeLauncher.Core;

/// <summary>
/// Tiny runtime localization: every user-visible text is written as Loc.T("English", "Türkçe").
/// English is the default; Turkish can be chosen on the Settings page.
/// </summary>
public static class Loc
{
    public const string English = "en";
    public const string Turkish = "tr";

    public static string Language
    {
        get
        {
            var l = Settings.Current.Language;
            return string.Equals(l, Turkish, System.StringComparison.OrdinalIgnoreCase) ? Turkish : English;
        }
    }

    public static bool IsTurkish { get { return Language == Turkish; } }

    public static string T(string en, string tr)
    {
        return IsTurkish ? tr : en;
    }
}
