using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ClaudeLauncher.UI.Pages;

/// <summary>Common skeleton of the pages in the main window: title, subtitle and a scrollable body.</summary>
public abstract class PageBase : UserControl
{
    /// <summary>The title and the body share one centered column of at most this width (Stretch + MaxWidth keeps it centered), so both sides of the window stay balanced and the cards line up with the heading.</summary>
    const double ContentMax = 1000;

    protected readonly StackPanel Body;

    protected PageBase(string title, string subtitle)
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var head = new StackPanel { Margin = new Thickness(32, 30, 32, 6), MaxWidth = ContentMax, HorizontalAlignment = HorizontalAlignment.Stretch };
        head.Children.Add(Ui.Text(title, 28, null, true));
        var sub = Ui.Muted(subtitle, 13.5);
        sub.Margin = new Thickness(0, 5, 0, 0);
        head.Children.Add(sub);
        // A thin line under the heading that fades out to the right.
        var rule = new Border { Height = 1, Margin = new Thickness(0, 18, 0, 0) };
        var fade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        fade.GradientStops.Add(new GradientStop(Theme.Line.Color, 0));
        fade.GradientStops.Add(new GradientStop(Color.FromArgb(0, Theme.Line.Color.R, Theme.Line.Color.G, Theme.Line.Color.B), 1));
        rule.Background = fade;
        head.Children.Add(rule);
        root.Children.Add(head);

        Body = new StackPanel { Margin = new Thickness(32, 20, 32, 32), MaxWidth = ContentMax, HorizontalAlignment = HorizontalAlignment.Stretch };
        var sv = new ScrollViewer
        {
            // The bar is hidden (it only unbalanced the layout); the mouse wheel, touchpad, touch and keyboard still scroll.
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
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
