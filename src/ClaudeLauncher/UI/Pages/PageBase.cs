using System.Windows;
using System.Windows.Controls;

namespace ClaudeLauncher.UI.Pages;

/// <summary>Common skeleton of the pages in the main window: title, subtitle and a scrollable body.</summary>
public abstract class PageBase : UserControl
{
    protected readonly StackPanel Body;

    protected PageBase(string title, string subtitle)
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var head = new StackPanel { Margin = new Thickness(32, 28, 32, 4) };
        head.Children.Add(Ui.Text(title, 26, null, true));
        var sub = Ui.Muted(subtitle, 13.5);
        sub.Margin = new Thickness(0, 4, 0, 0);
        head.Children.Add(sub);
        root.Children.Add(head);

        Body = new StackPanel { Margin = new Thickness(32, 16, 32, 32), MaxWidth = 940, HorizontalAlignment = HorizontalAlignment.Left };
        var sv = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = Body
        };
        Grid.SetRow(sv, 1);
        root.Children.Add(sv);

        Content = root;
        AllowDrop = true;
    }

    /// <summary>Builds the body from scratch.</summary>
    public void Refresh()
    {
        Body.Children.Clear();
        Build();
    }

    protected abstract void Build();

    /// <summary>Called when the page becomes visible.</summary>
    public virtual void OnShown() { Refresh(); }

    /// <summary>Called every 10 s while the page is visible.</summary>
    public virtual void Tick() { }

    /// <summary>Adds an item with spacing to the bottom of the body.</summary>
    protected void Add(UIElement el, double bottom = 14)
    {
        if (el is FrameworkElement fe) fe.Margin = new Thickness(fe.Margin.Left, fe.Margin.Top, fe.Margin.Right, bottom);
        Body.Children.Add(el);
    }
}
