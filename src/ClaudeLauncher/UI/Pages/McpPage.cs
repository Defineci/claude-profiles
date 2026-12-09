using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ClaudeLauncher.Core;

namespace ClaudeLauncher.UI.Pages;

/// <summary>Add MCP servers once and have them written to every profile's Claude.</summary>
public class McpPage : PageBase
{
    string _message = "";
    bool _messageIsError;
    string _input = "";
    string _name = "";

    public McpPage() : base(Loc.T("MCP servers", "MCP sunucuları"),
        Loc.T("Add servers once; use them in all your Claude accounts (profiles).", "Buraya bir kez ekle; tüm Claude hesaplarında (profillerde) kullanılsın.")) { }

    protected override void Build()
    {
        BuildAddCard();
        BuildToolbar();

        if (!string.IsNullOrEmpty(_message))
            Add(Ui.Text(_message, 13, _messageIsError ? Theme.Danger : Theme.Ok, false, true), 12);

        BuildList();
    }

    // ---------------- Add card ----------------

    void BuildAddCard()
    {
        var title = Ui.Text(Loc.T("Add a new server", "Yeni sunucu ekle"), 15, null, true);
        title.Margin = new Thickness(0, 0, 0, 6);

        var help = Ui.Muted(
            Loc.T("An MCP server's install page usually gives code like the example below. Copy it as is and paste it into the box. ", "Bir MCP sunucusunun kurulum sayfasında genellikle aşağıdakine benzer bir kod verilir. Onu olduğu gibi kopyalayıp kutuya yapıştır. ") +
            Loc.T("A single-line command also works (for example: npx -y @playwright/mcp).", "Tek satırlık bir komut da olur (örneğin: npx -y @playwright/mcp)."));
        help.Margin = new Thickness(0, 0, 0, 8);

        var example = new TextBlock
        {
            Text = "{ \"mcpServers\": { \"blender\": { \"command\": \"uvx\", \"args\": [\"blender-mcp\"] } } }",
            FontFamily = Theme.MonoFont,
            FontSize = 12,
            Foreground = Theme.Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10)
        };

        var input = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            FontFamily = Theme.MonoFont,
            FontSize = 12.5,
            Height = 130,
            Text = _input
        };
        input.TextChanged += (s, e) => { _input = input.Text; };

        var nameLabel = Ui.Muted(Loc.T("Name (only needed if you pasted a single command or a single server):", "Ad (yalnızca tek komut ya da tek sunucu yapıştırdıysan gerekli):"), 12.5, false);
        nameLabel.VerticalAlignment = VerticalAlignment.Center;
        nameLabel.Margin = new Thickness(0, 0, 10, 0);
        var nameBox = new TextBox { Width = 190, MaxLength = 40, Text = _name, Padding = new Thickness(6, 6, 6, 6) };
        nameBox.TextChanged += (s, e) => { _name = nameBox.Text; };
        var nameRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 14) };
        nameRow.Children.Add(nameLabel);
        nameRow.Children.Add(nameBox);

        var add = Ui.Btn(Loc.T("Add and apply to all profiles", "Ekle ve tüm profillere uygula"), AddFromInput, Theme.GAdd, "BtnPrimary");
        add.HorizontalAlignment = HorizontalAlignment.Left;

        Add(Ui.Card(Ui.Col(title, help, example, input, nameRow, add)));
    }

    void AddFromInput()
    {
        var items = new List<KeyValuePair<string, JsonObject>>();
        var err = McpLibrary.Parse(_input, _name, items);
        if (err != null) { SetMessage(err, true); return; }
        McpLibrary.Upsert(items);
        _input = "";
        _name = "";
        Apply(items.Count + Loc.T(" server(s) added (", " sunucu eklendi (") + string.Join(", ", items.Select(i => i.Key)) + ")");
    }

    // ---------------- Toolbar ----------------

    void BuildToolbar()
    {
        var row = new WrapPanel { Orientation = Orientation.Horizontal };
        var import = Ui.Btn(Loc.T("Import from existing settings", "Mevcut ayarlardan içe aktar"), ImportExisting, Theme.GSearch);
        var apply = Ui.Btn(Loc.T("Apply to all profiles now", "Şimdi tüm profillere uygula"), ApplyNow, Theme.GRefresh);
        import.Margin = new Thickness(0, 0, 10, 8);
        apply.Margin = new Thickness(0, 0, 10, 8);
        row.Children.Add(import);
        row.Children.Add(apply);
        Add(row, 4);

        var toggle = Ui.Toggle(Settings.Current.McpInMain, v =>
        {
            Settings.Current.McpInMain = v;
            Settings.Save();
            if (v) ApplyNow();
            else SetMessage(Loc.T("Main Claude will no longer be written to. (Anything written earlier stays in place.)", "Artık ana Claude'a yazılmayacak. (Daha önce yazılanlar yerinde kalır.)"), false);
        });
        var mainRow = Ui.SettingRow(Loc.T("Also apply to main Claude", "Ana Claude'a da uygula"),
            Loc.T("Also write the servers in the list to the main Claude app's config file, in addition to the profiles.", "Listedeki sunucular profillere ek olarak ana Claude uygulamasının ayar dosyasına da yazılsın."), toggle);
        Add(Ui.Card(mainRow), 12);
    }

    void ImportExisting()
    {
        var owner = Window.GetWindow(this);
        var found = McpLibrary.Discover();
        if (found.Count == 0)
        {
            var sb = new StringBuilder();
            sb.AppendLine(Loc.T("No server that is not already in the list was found in main Claude, the profiles, or their backup files.", "Ana Claude'da, profillerde ve yedek dosyalarında listede olmayan bir sunucu bulunamadı."));
            sb.AppendLine();
            sb.AppendLine(Loc.T("Places checked:", "Bakılan yerler:"));
            foreach (var d in McpLibrary.ScanDirs())
                sb.AppendLine("• " + d.Key + ": " + d.Value + (System.IO.Directory.Exists(d.Value) ? "" : Loc.T("  (folder missing)", "  (klasör yok)")));
            Dialogs.Info(owner, Loc.T("No new servers found", "Yeni sunucu bulunamadı"), sb.ToString());
            return;
        }

        var list = new StringBuilder();
        foreach (var f in found) list.AppendLine("• " + f.Name + "   (" + f.Source + ")");
        if (!Dialogs.Confirm(owner, found.Count + Loc.T(" server(s) found", " sunucu bulundu"),
            list + Loc.T("\nAdd them all to the list and write them to all profiles? You can delete any you don't want from the list afterwards.", "\nHepsi listeye eklenip tüm profillere yazılsın mı? Beğenmediğini sonra listeden silebilirsin."), Loc.T("Add", "Ekle"), false)) return;

        McpLibrary.Upsert(found.Select(f => new KeyValuePair<string, JsonObject>(f.Name, f.Entry)));
        Apply(found.Count + Loc.T(" server(s) added to the list", " sunucu listeye alındı"));
    }

    void ApplyNow()
    {
        if (McpLibrary.Load().Count == 0) { SetMessage(Loc.T("The list has no servers. Add or import one first.", "Listede sunucu yok. Önce bir sunucu ekle ya da içe aktar."), true); return; }
        Apply(null);
    }

    async void Apply(string prefix)
    {
        var errors = await Task.Run(() => McpLibrary.ApplyToAll());
        var head = string.IsNullOrEmpty(prefix) ? Loc.T("Written to all profiles", "Tüm profillere yazıldı") : prefix + Loc.T(" and written to all profiles", " ve tüm profillere yazıldı");
        if (errors.Count == 0) SetMessage(head + Loc.T(". Close Claude windows and reopen them.", ". Claude pencerelerini kapatıp yeniden aç."), false);
        else SetMessage((string.IsNullOrEmpty(prefix) ? Loc.T("Could not write to some profiles", "Bazı profillere yazılamadı") : prefix + Loc.T(", but could not write to some profiles", ", ama bazı profillere yazılamadı")) + ": " + string.Join("; ", errors), true);
    }

    void SetMessage(string text, bool error)
    {
        _message = text;
        _messageIsError = error;
        Refresh();
    }

    // ---------------- List ----------------

    void BuildList()
    {
        var servers = McpLibrary.Load();
        if (servers.Count == 0)
        {
            var icon = Ui.Icon(Theme.GLink, 30, Theme.Muted);
            var t1 = Ui.Text(Loc.T("No servers yet", "Henüz sunucu yok"), 16, null, true);
            var t2 = Ui.Muted(Loc.T("Paste a server's code above, or use \"Import from existing settings\" to bring in the ones already set up in Claude.", "Yukarıya bir sunucunun kodunu yapıştır ya da \"Mevcut ayarlardan içe aktar\" ile Claude'da zaten kurulu olanları buraya al."));
            t2.TextAlignment = TextAlignment.Center;
            t2.MaxWidth = 520;
            foreach (FrameworkElement c in new FrameworkElement[] { icon, t1, t2 })
            {
                c.HorizontalAlignment = HorizontalAlignment.Center;
                c.Margin = new Thickness(0, 4, 0, 4);
            }
            var card = Ui.Card(Ui.Col(icon, t1, t2), 34);
            card.BorderBrush = Theme.Line;
            Add(card);
            return;
        }

        var list = new StackPanel();
        bool first = true;
        foreach (var kv in servers)
        {
            var entry = kv.Value as JsonObject;
            if (entry == null) continue;
            if (!first) list.Children.Add(Ui.Divider(2));
            first = false;
            list.Children.Add(ServerRow(kv.Key, entry));
        }
        Add(Ui.Card(list, 8));
    }

    UIElement ServerRow(string name, JsonObject entry)
    {
        var g = new Grid { Margin = new Thickness(10, 10, 10, 10) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var summary = McpLibrary.Summary(entry);
        var mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        mid.Children.Add(Ui.Text(name, 14.5, null, true));
        var sum = Ui.Muted(summary, 12.5, false);
        sum.TextTrimming = TextTrimming.CharacterEllipsis;
        sum.ToolTip = summary;
        sum.Margin = new Thickness(0, 2, 12, 0);
        mid.Children.Add(sum);
        Grid.SetColumn(mid, 0);
        g.Children.Add(mid);

        var chip = ScopeChip.Create(
            () => Scope.McpSelection(name),
            sel => Scope.SetMcp(name, sel, ProfileManager.Numbers()),
            () => Apply(Loc.T("Selection saved", "Seçim kaydedildi")));
        if (chip != null)
        {
            ((FrameworkElement)chip).Margin = new Thickness(8, 0, 10, 0);
            Grid.SetColumn(chip, 1);
            g.Children.Add(chip);
        }

        var edit = Ui.IconBtn(Theme.GEdit, Loc.T("Edit (moves the entry into the box above)", "Düzenle (ayarı yukarıdaki kutuya getirir)"), () => EditServer(name, entry));
        edit.Margin = new Thickness(0, 0, 4, 0);
        Grid.SetColumn(edit, 2);
        g.Children.Add(edit);

        var del = Ui.IconBtn(Theme.GDelete, Loc.T("Delete server", "Sunucuyu sil"), () => DeleteServer(name));
        Grid.SetColumn(del, 3);
        g.Children.Add(del);
        return g;
    }

    void EditServer(string name, JsonObject entry)
    {
        _input = McpLibrary.ToEditableJson(name, entry);
        _name = "";
        SetMessage("\"" + name + Loc.T("\" moved into the box above. Edit it and press \"Add and apply to all profiles\" again; a server with the same name is overwritten.", "\" yukarıdaki kutuya getirildi. Düzenleyip tekrar \"Ekle ve tüm profillere uygula\"ya bas; aynı adlı sunucunun üzerine yazılır."), false);
    }

    async void DeleteServer(string name)
    {
        if (!Dialogs.Confirm(Window.GetWindow(this), Loc.T("Delete server", "Sunucuyu sil"),
            "\"" + name + Loc.T("\" will be removed from the list and from every profile's settings. If main Claude has it too, the next sync adds it back to the profiles.", "\" listeden silinecek ve tüm profillerin ayarından kaldırılacak. Ana Claude'da da varsa, bir sonraki senkronda profillere yeniden eklenir."), Loc.T("Delete", "Sil"), true)) return;
        McpLibrary.Remove(name);
        var errors = await Task.Run(() => McpLibrary.RemoveFromAll(name));
        SetMessage(errors.Count == 0 ? "\"" + name + Loc.T("\" deleted. Close Claude windows and reopen them.", "\" silindi. Claude pencerelerini kapatıp yeniden aç.") : Loc.T("Could not remove from some profiles: ", "Bazı profillerden kaldırılamadı: ") + string.Join("; ", errors), errors.Count > 0);
    }
}
