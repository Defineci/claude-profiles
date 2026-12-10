using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using ClaudeLauncher.Core;

namespace ClaudeLauncher.UI;

/// <summary>Simple dialog windows that match the app's theme (instead of MessageBox).</summary>
public static class Dialogs
{
    class Dlg : Window
    {
        public Dlg(Window owner, string title)
        {
            Title = title;
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            ShowInTaskbar = false;
            Topmost = true;
            Background = Theme.Bg;
            Foreground = Theme.Text;
            FontFamily = Theme.UiFont;
            MinWidth = 380;
            MaxWidth = 520;
            if (owner != null && owner.IsVisible) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; }
            else WindowStartupLocation = WindowStartupLocation.CenterScreen;
            SourceInitialized += (s, e) => NativeMethods.UseDarkTitleBar(new WindowInteropHelper(this).Handle);
            KeyDown += (s, e) => { if (e.Key == Key.Escape) { DialogResult = false; } };
        }
    }

    static StackPanel Buttons(Dlg d, string ok, bool danger, string cancel, Action onOk)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
        if (cancel != null)
        {
            var c = Ui.Btn(cancel, () => { d.DialogResult = false; });
            c.Margin = new Thickness(0, 0, 8, 0);
            c.IsCancel = true;
            row.Children.Add(c);
        }
        var o = Ui.Btn(ok, () => { if (onOk != null) onOk(); d.DialogResult = true; }, null, danger ? "BtnDanger" : "BtnPrimary");
        o.IsDefault = true;
        row.Children.Add(o);
        return row;
    }

    /// <summary>Yes/No confirmation. danger: red button for irreversible actions such as delete.</summary>
    public static bool Confirm(Window owner, string title, string message, string okText = null, bool danger = false, string cancelText = null)
    {
        if (okText == null) okText = Loc.T("Yes", "Evet");
        if (cancelText == null) cancelText = Loc.T("Cancel", "Vazgeç");
        var d = new Dlg(owner, title);
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(Ui.Text(title, 17, null, true));
        var msg = Ui.Text(message, 13, Theme.Muted, false, true);
        msg.Margin = new Thickness(0, 10, 0, 0);
        root.Children.Add(msg);
        root.Children.Add(Buttons(d, okText, danger, cancelText, null));
        d.Content = root;
        return d.ShowDialog() == true;
    }

    public static void Info(Window owner, string title, string message)
    {
        var d = new Dlg(owner, title);
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(Ui.Text(title, 17, null, true));
        var msg = Ui.Text(message, 13, Theme.Muted, false, true);
        msg.Margin = new Thickness(0, 10, 0, 0);
        root.Children.Add(msg);
        root.Children.Add(Buttons(d, Loc.T("OK", "Tamam"), false, null, null));
        d.Content = root;
        d.ShowDialog();
    }

    public class ReportInput
    {
        public string Message = "";
        public string Contact = "";
        public bool IncludeReport = true;
    }

    /// <summary>
    /// The "Report a problem" form: what went wrong, an optional way to reach the person, and whether to attach the diagnostics report.
    /// autoSend: true when the app can send the report by itself (changes the wording only). Returns null when cancelled.
    /// </summary>
    public static ReportInput Report(Window owner, bool autoSend)
    {
        var d = new Dlg(owner, Loc.T("Report a problem", "Sorun bildir"));
        var root = new StackPanel { Margin = new Thickness(24), Width = 440 };
        root.Children.Add(Ui.Text(Loc.T("Report a problem", "Sorun bildir"), 17, null, true));

        var intro = Ui.Text(autoSend
            ? Loc.T("Tell us what went wrong. The app adds a diagnostics report by itself and sends both to the developer. Nothing else is sent.",
                    "Neyin yanlış gittiğini yaz. Uygulama tanı raporunu kendisi ekler ve ikisini birlikte geliştiriciye gönderir. Başka hiçbir şey gönderilmez.")
            : Loc.T("Tell us what went wrong. The report is copied to your clipboard and GitHub's bug page opens, where you paste it.",
                    "Neyin yanlış gittiğini yaz. Rapor panoya kopyalanır ve GitHub'ın hata sayfası açılır; orada yapıştırırsın."),
            13, Theme.Muted, false, true);
        intro.Margin = new Thickness(0, 10, 0, 14);
        root.Children.Add(intro);

        var l1 = Ui.Text(Loc.T("What went wrong?", "Ne yanlış gitti?"), 13, null, true);
        l1.Margin = new Thickness(0, 0, 0, 6);
        root.Children.Add(l1);
        var msg = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Height = 110,
            MaxLength = ReportSender.MaxMessage
        };
        root.Children.Add(msg);

        var l2 = Ui.Text(Loc.T("How can we reach you? (optional, e.g. an email or Discord name)", "Sana nasıl ulaşalım? (isteğe bağlı, örn. e-posta ya da Discord adı)"), 13, null, true);
        l2.Margin = new Thickness(0, 14, 0, 6);
        root.Children.Add(l2);
        var contact = new TextBox { MaxLength = ReportSender.MaxContact };
        root.Children.Add(contact);

        var tog = Ui.Toggle(true, null);
        tog.Margin = new Thickness(0, 0, 14, 0);
        var togText = Ui.Col(
            Ui.Text(Loc.T("Include the diagnostics report", "Tanı raporunu ekle"), 13),
            Ui.Muted(Loc.T("Paths and setting names only. Your Windows user name is hidden. No accounts or chats.", "Yalnızca yollar ve ayar adları. Windows kullanıcı adın gizlenir. Hesap ya da sohbet yok."), 12));
        var togRow = Ui.Row(tog, togText);
        togRow.Margin = new Thickness(0, 16, 0, 0);
        root.Children.Add(togRow);

        var err = Ui.Text("", 12.5, Theme.Danger, false, true);
        err.Margin = new Thickness(0, 10, 0, 0);
        root.Children.Add(err);

        ReportInput result = null;
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        var cancel = Ui.Btn(Loc.T("Cancel", "Vazgeç"), () => { d.DialogResult = false; });
        cancel.Margin = new Thickness(0, 0, 8, 0);
        cancel.IsCancel = true;
        row.Children.Add(cancel);
        var send = Ui.Btn(autoSend ? Loc.T("Send", "Gönder") : Loc.T("Continue", "Devam"), () =>
        {
            if (msg.Text.Trim().Length < 3) { err.Text = Loc.T("Please describe the problem first.", "Lütfen önce sorunu yaz."); msg.Focus(); return; }
            result = new ReportInput { Message = msg.Text.Trim(), Contact = contact.Text.Trim(), IncludeReport = tog.IsChecked == true };
            d.DialogResult = true;
        }, null, "BtnPrimary");
        row.Children.Add(send);
        root.Children.Add(row);

        d.Content = root;
        d.Loaded += (s, e) => msg.Focus();
        return d.ShowDialog() == true ? result : null;
    }

    /// <summary>Single-line text input. Returns null when cancelled.</summary>
    public static string Prompt(Window owner, string title, string label, string initial)
    {
        var d = new Dlg(owner, title);
        var root = new StackPanel { Margin = new Thickness(24), Width = 340 };
        root.Children.Add(Ui.Text(title, 17, null, true));
        var l = Ui.Text(label, 13, Theme.Muted, false, true);
        l.Margin = new Thickness(0, 10, 0, 8);
        root.Children.Add(l);
        var tb = new TextBox { Text = initial ?? "", MaxLength = 40 };
        root.Children.Add(tb);
        string result = null;
        root.Children.Add(Buttons(d, Loc.T("Save", "Kaydet"), false, Loc.T("Cancel", "Vazgeç"), () => { result = tb.Text; }));
        d.Content = root;
        d.Loaded += (s, e) => { tb.Focus(); tb.SelectAll(); };
        return d.ShowDialog() == true ? result : null;
    }
}
