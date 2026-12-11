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

    /// <summary>
    /// The "Report a problem" form: one box for what went wrong (the diagnostics report is always attached by the caller).
    /// autoSend: true when the app can send the report by itself (changes the wording only). Returns the text, or null when cancelled.
    /// </summary>
    public static string Report(Window owner, bool autoSend)
    {
        var d = new Dlg(owner, Loc.T("Report a problem", "Sorun bildir"));
        var root = new StackPanel { Margin = new Thickness(24), Width = 440 };
        root.Children.Add(Ui.Text(Loc.T("Report a problem", "Sorun bildir"), 17, null, true));

        var intro = Ui.Text(autoSend
            ? Loc.T("Tell us what went wrong. The app adds a diagnostics report by itself and sends both to the developer.",
                    "Neyin yanlış gittiğini yaz. Uygulama tanı raporunu kendisi ekler ve ikisini birlikte geliştiriciye gönderir.")
            : Loc.T("Tell us what went wrong. The report is copied to your clipboard and GitHub's bug page opens, where you paste it.",
                    "Neyin yanlış gittiğini yaz. Rapor panoya kopyalanır ve GitHub'ın hata sayfası açılır; orada yapıştırırsın."),
            13, Theme.Muted, false, true);
        intro.Margin = new Thickness(0, 10, 0, 14);
        root.Children.Add(intro);

        var msg = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Height = 130,
            MaxLength = ReportSender.MaxMessage
        };
        root.Children.Add(msg);

        var note = Ui.Muted(Loc.T("The report has paths and setting names only. Your Windows user name is hidden. No accounts, no chats.",
                                  "Raporda yalnızca yollar ve ayar adları var. Windows kullanıcı adın gizlenir. Hesap ya da sohbet yok."), 12);
        note.Margin = new Thickness(0, 10, 0, 0);
        root.Children.Add(note);

        var err = Ui.Text("", 12.5, Theme.Danger, false, true);
        err.Margin = new Thickness(0, 8, 0, 0);
        root.Children.Add(err);

        string result = null;
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        var cancel = Ui.Btn(Loc.T("Cancel", "Vazgeç"), () => { d.DialogResult = false; });
        cancel.Margin = new Thickness(0, 0, 8, 0);
        cancel.IsCancel = true;
        row.Children.Add(cancel);
        var send = Ui.Btn(autoSend ? Loc.T("Send", "Gönder") : Loc.T("Continue", "Devam"), () =>
        {
            if (msg.Text.Trim().Length < 3) { err.Text = Loc.T("Please describe the problem first.", "Lütfen önce sorunu yaz."); msg.Focus(); return; }
            result = msg.Text.Trim();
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
