using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ClaudeLauncher.Core;

/// <summary>A small fixed palette so each profile can get a color that is easy to tell apart.</summary>
public static class ProfileColors
{
    public class Swatch
    {
        public string Hex;
        public string EnglishName;
        public string TurkishName;
        public string Name { get { return Loc.T(EnglishName, TurkishName); } }
    }

    public static readonly Swatch[] Palette =
    {
        new Swatch { Hex = "#E5484D", EnglishName = "Red",    TurkishName = "Kırmızı" },
        new Swatch { Hex = "#F76B15", EnglishName = "Orange", TurkishName = "Turuncu" },
        new Swatch { Hex = "#F5B301", EnglishName = "Yellow", TurkishName = "Sarı" },
        new Swatch { Hex = "#30A46C", EnglishName = "Green",  TurkishName = "Yeşil" },
        new Swatch { Hex = "#12A594", EnglishName = "Teal",   TurkishName = "Turkuaz" },
        new Swatch { Hex = "#3E63DD", EnglishName = "Blue",   TurkishName = "Mavi" },
        new Swatch { Hex = "#8E4EC6", EnglishName = "Purple", TurkishName = "Mor" },
        new Swatch { Hex = "#D6409F", EnglishName = "Pink",   TurkishName = "Pembe" },
    };

    static readonly Regex HexRx = new Regex("^#[0-9A-Fa-f]{6}$");

    /// <summary>The chosen color of a profile, or null when none was chosen.</summary>
    public static string Get(int n)
    {
        string hex;
        if (Settings.Current.ProfileColors.TryGetValue(n.ToString(), out hex) && hex != null && HexRx.IsMatch(hex)) return hex.ToUpperInvariant();
        return null;
    }

    /// <summary>hex = null (or not a valid color) removes the color.</summary>
    public static void Set(int n, string hex)
    {
        var d = Settings.Current.ProfileColors;
        if (hex != null && HexRx.IsMatch(hex)) d[n.ToString()] = hex.ToUpperInvariant();
        else d.Remove(n.ToString());
        Settings.Save();
    }
}
