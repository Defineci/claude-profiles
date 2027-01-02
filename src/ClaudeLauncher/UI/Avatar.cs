using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClaudeLauncher.Core;
using Microsoft.Win32;

namespace ClaudeLauncher.UI;

/// <summary>
/// Pictures for profiles, skills and MCP servers: loading them, choosing a new one, and the round-cornered tile that shows
/// them (or a colored icon tile when there is no picture yet). The files themselves are handled by Core\ImageStore.cs.
/// </summary>
public static class Avatar
{
    /// <summary>Pictures are cropped to a square and shrunk to at most this many pixels before they are stored.</summary>
    const int StoredSize = 256;

    static readonly Dictionary<string, KeyValuePair<long, BitmapSource>> Cache = new Dictionary<string, KeyValuePair<long, BitmapSource>>();

    /// <summary>The picture of an item, or null if it has none. Must be called on the UI thread.</summary>
    public static BitmapSource Load(string kind, string id)
    {
        try
        {
            var path = ImageStore.PathFor(kind, id);
            long stamp = ImageStore.Stamp(kind, id);
            if (stamp == 0) { Cache.Remove(path); return null; }
            KeyValuePair<long, BitmapSource> hit;
            if (Cache.TryGetValue(path, out hit) && hit.Key == stamp) return hit.Value;

            var bi = new BitmapImage();
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.StreamSource = fs;
                bi.EndInit();
            }
            bi.Freeze();
            Cache[path] = new KeyValuePair<long, BitmapSource>(stamp, bi);
            return bi;
        }
        catch (Exception e)
        {
            Log.Write("image load error: " + e.Message);
            return null;
        }
    }

    public static void Remove(string kind, string id)
    {
        ImageStore.Delete(kind, id);
        Cache.Remove(ImageStore.PathFor(kind, id));
    }

    /// <summary>Asks for an image file and stores it as the picture of the item. Returns true if the picture changed.</summary>
    public static bool Pick(Window owner, string kind, string id)
    {
        var dlg = new OpenFileDialog
        {
            Title = Loc.T("Choose an image", "Görsel seç"),
            Filter = Loc.T("Images (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico|All files (*.*)|*.*",
                           "Görseller (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico|Tüm dosyalar (*.*)|*.*")
        };
        bool ok = owner != null ? dlg.ShowDialog(owner) == true : dlg.ShowDialog() == true;
        if (!ok) return false;

        byte[] png = null;
        try { png = Encode(dlg.FileName); }
        catch (Exception e) { Log.Write("image read error: " + e.Message); }

        if (png == null || !ImageStore.Save(kind, id, png))
        {
            Dialogs.Info(owner, Loc.T("Could not use this image", "Bu görsel kullanılamadı"),
                Loc.T("The file could not be read as a picture. Try a PNG or JPG file.", "Dosya bir resim olarak okunamadı. PNG ya da JPG dosyası dene."));
            return false;
        }
        Cache.Remove(ImageStore.PathFor(kind, id));
        return true;
    }

    /// <summary>Reads any picture WPF understands, crops it to a centered square, shrinks it and returns PNG bytes (null if it is not a picture).</summary>
    static byte[] Encode(string file)
    {
        BitmapSource src;
        using (var fs = File.OpenRead(file))
        {
            var dec = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            src = dec.Frames.OrderByDescending(f => f.PixelWidth * f.PixelHeight).FirstOrDefault();
        }
        if (src == null || src.PixelWidth < 1 || src.PixelHeight < 1) return null;

        int w = src.PixelWidth, h = src.PixelHeight;
        int side = Math.Min(w, h);
        BitmapSource cur = new CroppedBitmap(src, new Int32Rect((w - side) / 2, (h - side) / 2, side, side));
        if (side > StoredSize)
        {
            double k = (double)StoredSize / side;
            cur = new TransformedBitmap(cur, new ScaleTransform(k, k));
        }
        cur = new FormatConvertedBitmap(cur, PixelFormats.Bgra32, null, 0);

        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(cur));
        using (var ms = new MemoryStream())
        {
            enc.Save(ms);
            return ms.ToArray();
        }
    }

    /// <summary>
    /// A square tile for an item. With a picture: the picture with rounded corners. Without: the fallback image if one is given
    /// (the Claude logo for profiles), otherwise a tinted tile with the glyph in the color hex (#RRGGBB).
    /// editable = clicking the tile chooses a picture (or, if there is one, opens a small change/remove menu); changed runs afterwards.
    /// </summary>
    public static FrameworkElement Tile(string kind, string id, double size, string glyph, string hex, Action changed, BitmapSource fallback = null, bool editable = true)
    {
        var radius = new CornerRadius(Math.Round(size * 0.27));
        var root = new Grid { Width = size, Height = size, Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center };

        var pic = Load(kind, id);
        if (pic != null)
        {
            root.Children.Add(new Border
            {
                CornerRadius = radius,
                Background = new ImageBrush(pic) { Stretch = Stretch.UniformToFill },
                BorderBrush = Theme.Brush("#33FFFFFF"),
                BorderThickness = new Thickness(1)
            });
        }
        else if (fallback != null)
        {
            // Same rounded shape as a chosen picture, so the corners match whatever frame is drawn around the tile.
            var logo = new Border
            {
                CornerRadius = radius,
                Background = new ImageBrush(fallback) { Stretch = Stretch.UniformToFill }
            };
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            root.Children.Add(logo);
        }
        else
        {
            root.Children.Add(new Border
            {
                CornerRadius = radius,
                Background = Theme.Tint(hex, "2E"),
                BorderBrush = Theme.Tint(hex, "66"),
                BorderThickness = new Thickness(1),
                Child = Ui.Icon(glyph, Math.Round(size * 0.42), Theme.Brush(hex))
            });
        }

        if (!editable) return root;

        var veil = new Border
        {
            CornerRadius = radius,
            Background = Theme.Brush("#AA000000"),
            Visibility = Visibility.Collapsed,
            Child = Ui.Icon(Theme.GCamera, Math.Round(size * 0.36), Brushes.White)
        };
        root.Children.Add(veil);
        root.Cursor = Cursors.Hand;
        root.ToolTip = Loc.T("Click to choose or change the image", "Görsel seçmek ya da değiştirmek için tıkla");
        root.MouseEnter += (s, e) => veil.Visibility = Visibility.Visible;
        root.MouseLeave += (s, e) => veil.Visibility = Visibility.Collapsed;
        root.MouseLeftButtonUp += (s, e) =>
        {
            e.Handled = true;
            var owner = Window.GetWindow(root);
            if (ImageStore.Has(kind, id)) ShowMenu(root, owner, kind, id, changed);
            else if (Pick(owner, kind, id) && changed != null) changed();
        };
        return root;
    }

    static void ShowMenu(FrameworkElement target, Window owner, string kind, string id, Action changed)
    {
        var cm = new ContextMenu { Style = Theme.Style("CtxMenu"), PlacementTarget = target, Placement = PlacementMode.Bottom };
        var change = new MenuItem { Header = Loc.T("Change image", "Görseli değiştir"), Style = Theme.Style("CtxItemNormal") };
        change.Click += (s, e) => { if (Pick(owner, kind, id) && changed != null) changed(); };
        var remove = new MenuItem { Header = Loc.T("Remove image", "Görseli kaldır"), Style = Theme.Style("CtxItemDanger") };
        remove.Click += (s, e) => { Remove(kind, id); if (changed != null) changed(); };
        cm.Items.Add(change);
        cm.Items.Add(remove);
        cm.IsOpen = true;
    }

    /// <summary>A stable, pleasant color for an item that has no color of its own (skills and MCP servers), taken from its name.</summary>
    public static string ColorFor(string id)
    {
        uint h = 2166136261;
        foreach (var c in id ?? "") { h ^= c; h *= 16777619; }
        return Theme.BadgeColors[(int)(h % (uint)Theme.BadgeColors.Length)];
    }
}
