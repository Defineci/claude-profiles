using System;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace ClaudeLauncher.UI;

/// <summary>Colors, fonts and the app-wide style dictionary.</summary>
public static class Theme
{
    // ---- Color palette (dark theme) ----
    public const string BgHex = "#131317";
    public const string SidebarHex = "#18181D";
    public const string CardHex = "#1E1E24";
    public const string CardHoverHex = "#27272F";
    public const string FieldHex = "#16161B";
    public const string LineHex = "#2B2B34";
    public const string TextHex = "#F0F0F3";
    public const string MutedHex = "#9A9AA8";
    public const string AccentHex = "#D97757";
    public const string AccentHoverHex = "#E58A6B";
    public const string AccentPressHex = "#C4664A";
    public const string DangerHex = "#E5534B";
    public const string OkHex = "#3DDC84";
    public const string RecentHex = "#EF4444";
    public const string OlderHex = "#F59E0B";
    public const string FlyoutBgHex = "#FA1E1F23";
    public const string FlyoutLineHex = "#26FFFFFF";
    public const string HoverHex = "#26FFFFFF";

    static readonly BrushConverter Conv = new BrushConverter();

    public static SolidColorBrush Brush(string hex)
    {
        var b = (SolidColorBrush)Conv.ConvertFromString(hex);
        b.Freeze();
        return b;
    }

    public static readonly SolidColorBrush Bg = Brush(BgHex);
    public static readonly SolidColorBrush Sidebar = Brush(SidebarHex);
    public static readonly SolidColorBrush Card = Brush(CardHex);
    public static readonly SolidColorBrush CardHover = Brush(CardHoverHex);
    public static readonly SolidColorBrush Field = Brush(FieldHex);
    public static readonly SolidColorBrush Line = Brush(LineHex);
    public static readonly SolidColorBrush Text = Brush(TextHex);
    public static readonly SolidColorBrush Muted = Brush(MutedHex);
    public static readonly SolidColorBrush Accent = Brush(AccentHex);
    public static readonly SolidColorBrush Danger = Brush(DangerHex);
    public static readonly SolidColorBrush Ok = Brush(OkHex);
    public static readonly SolidColorBrush White = Brush("#FFFFFF");
    public static readonly SolidColorBrush Transparent = Brush("#00000000");
    public static readonly SolidColorBrush FlyoutBg = Brush(FlyoutBgHex);
    public static readonly SolidColorBrush FlyoutLine = Brush(FlyoutLineHex);
    public static readonly SolidColorBrush Hover = Brush(HoverHex);

    /// <summary>Card fill: a very slight top-to-bottom gradient gives the cards some depth without any blur effect (which would soften the text).</summary>
    public static readonly Brush CardFill = Gradient("#23232A", "#1C1C22");
    /// <summary>Soft accent-colored glow in the top-left corner of the page area.</summary>
    public static readonly Brush Glow = MakeGlow();

    static Brush Gradient(string top, string bottom)
    {
        var b = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(top), (Color)ColorConverter.ConvertFromString(bottom), 90);
        b.Freeze();
        return b;
    }

    static Brush MakeGlow()
    {
        var b = new RadialGradientBrush { Center = new Point(0.1, 0), GradientOrigin = new Point(0.1, 0), RadiusX = 0.9, RadiusY = 0.7 };
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0x26, 0xD9, 0x77, 0x57), 0));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0xD9, 0x77, 0x57), 1));
        b.Freeze();
        return b;
    }

    /// <summary>A see-through version of a #RRGGBB color; alpha is two hex digits ("26" = about 15%).</summary>
    public static SolidColorBrush Tint(string hex, string alpha)
    {
        if (hex == null || hex.Length != 7 || hex[0] != '#') hex = AccentHex;
        return Brush("#" + alpha + hex.Substring(1));
    }

    public static readonly string[] BadgeColors =
        { "#E8662B", "#2F7FC1", "#2EA86A", "#7B4FC4", "#E3A21A", "#D6336C", "#14A89A", "#6B7078", "#E0562F", "#2B7A9E" };

    public static string BadgeColor(int n) { return BadgeColors[(Math.Max(1, n) - 1) % BadgeColors.Length]; }

    /// <summary>The color the person picked for a profile, or the default one for its number.</summary>
    public static string ProfileHex(int n) { return ClaudeLauncher.Core.ProfileColors.Get(n) ?? BadgeColor(n); }

    public static string DotHex(ClaudeLauncher.Core.Dot d)
    {
        switch (d)
        {
            case ClaudeLauncher.Core.Dot.Running: return OkHex;
            case ClaudeLauncher.Core.Dot.Recent: return RecentHex;
            case ClaudeLauncher.Core.Dot.Older: return OlderHex;
            default: return null;
        }
    }

    // ---- Fonts ----
    public static readonly FontFamily UiFont = new FontFamily("Segoe UI Variable Text, Segoe UI");
    public static readonly FontFamily IconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
    public static readonly FontFamily MonoFont = new FontFamily("Cascadia Mono, Consolas, Courier New");

    // ---- Icon glyphs (Segoe MDL2 Assets) ----
    public const string GProfiles = "\uE716";
    public const string GLibrary = "\uE8F1";
    public const string GSync = "\uE895";
    public const string GSettings = "\uE713";
    public const string GInfo = "\uE946";
    public const string GAdd = "\uE710";
    public const string GRefresh = "\uE72C";
    public const string GCheck = "\uE73E";
    public const string GCancel = "\uE711";
    public const string GDelete = "\uE74D";
    public const string GPlay = "\uE768";
    public const string GStop = "\uE71A";
    public const string GEdit = "\uE70F";
    public const string GFolder = "\uE8B7";
    public const string GOpenWindow = "\uE8A7";
    public const string GPower = "\uE7E8";
    public const string GCopy = "\uE8C8";
    public const string GLink = "\uE71B";
    public const string GColor = "\uE790";
    public const string GCamera = "\uE722";
    public const string GSearch = "\uE721";

    public static void Install(Application app)
    {
        app.Resources = (ResourceDictionary)XamlReader.Parse(StylesXaml());
    }

    static string StylesXaml()
    {
        string x = @"
<ResourceDictionary xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                    xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">

  <SolidColorBrush x:Key=""BgBrush"" Color=""@Bg""/>
  <SolidColorBrush x:Key=""CardBrush"" Color=""@Card""/>
  <SolidColorBrush x:Key=""CardHoverBrush"" Color=""@CardHover""/>
  <SolidColorBrush x:Key=""FieldBrush"" Color=""@Field""/>
  <SolidColorBrush x:Key=""LineBrush"" Color=""@Line""/>
  <SolidColorBrush x:Key=""TextBrush"" Color=""@Text""/>
  <SolidColorBrush x:Key=""MutedBrush"" Color=""@Muted""/>
  <SolidColorBrush x:Key=""AccentBrush"" Color=""@Accent""/>
  <SolidColorBrush x:Key=""AccentHoverBrush"" Color=""@AccentHover""/>
  <SolidColorBrush x:Key=""AccentPressBrush"" Color=""@AccentPress""/>
  <SolidColorBrush x:Key=""DangerBrush"" Color=""@Danger""/>
  <LinearGradientBrush x:Key=""AccentGradient"" StartPoint=""0,0"" EndPoint=""0,1"">
    <GradientStop Color=""@AccentHover"" Offset=""0""/>
    <GradientStop Color=""@Accent"" Offset=""1""/>
  </LinearGradientBrush>

  <!-- Normal düğme -->
  <Style x:Key=""BtnGhost"" TargetType=""Button"">
    <Setter Property=""OverridesDefaultStyle"" Value=""True""/>
    <Setter Property=""Cursor"" Value=""Hand""/>
    <Setter Property=""Foreground"" Value=""{StaticResource TextBrush}""/>
    <Setter Property=""FontSize"" Value=""13""/>
    <Setter Property=""Padding"" Value=""14,8""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Button"">
          <Border x:Name=""Bd"" Background=""{StaticResource CardHoverBrush}"" BorderBrush=""{StaticResource LineBrush}""
                  BorderThickness=""1"" CornerRadius=""10"" Padding=""{TemplateBinding Padding}"">
            <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""
                              TextElement.Foreground=""{TemplateBinding Foreground}""/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""#34343E""/></Trigger>
            <Trigger Property=""IsPressed"" Value=""True""><Setter TargetName=""Bd"" Property=""Opacity"" Value=""0.8""/></Trigger>
            <Trigger Property=""IsEnabled"" Value=""False""><Setter Property=""Opacity"" Value=""0.45""/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Ana eylem düğmesi -->
  <Style x:Key=""BtnPrimary"" TargetType=""Button"">
    <Setter Property=""OverridesDefaultStyle"" Value=""True""/>
    <Setter Property=""Cursor"" Value=""Hand""/>
    <Setter Property=""Foreground"" Value=""White""/>
    <Setter Property=""FontSize"" Value=""13""/>
    <Setter Property=""FontWeight"" Value=""SemiBold""/>
    <Setter Property=""Padding"" Value=""16,9""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Button"">
          <Border x:Name=""Bd"" Background=""{StaticResource AccentGradient}"" CornerRadius=""10"" Padding=""{TemplateBinding Padding}"">
            <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""
                              TextElement.Foreground=""{TemplateBinding Foreground}""/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""{StaticResource AccentHoverBrush}""/></Trigger>
            <Trigger Property=""IsPressed"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""{StaticResource AccentPressBrush}""/></Trigger>
            <Trigger Property=""IsEnabled"" Value=""False""><Setter Property=""Opacity"" Value=""0.45""/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Tehlikeli eylem düğmesi -->
  <Style x:Key=""BtnDanger"" TargetType=""Button"">
    <Setter Property=""OverridesDefaultStyle"" Value=""True""/>
    <Setter Property=""Cursor"" Value=""Hand""/>
    <Setter Property=""Foreground"" Value=""{StaticResource DangerBrush}""/>
    <Setter Property=""FontSize"" Value=""13""/>
    <Setter Property=""Padding"" Value=""12,8""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Button"">
          <Border x:Name=""Bd"" Background=""Transparent"" BorderBrush=""#55E5534B"" BorderThickness=""1"" CornerRadius=""9"" Padding=""{TemplateBinding Padding}"">
            <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""
                              TextElement.Foreground=""{TemplateBinding Foreground}""/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""#22E5534B""/></Trigger>
            <Trigger Property=""IsPressed"" Value=""True""><Setter TargetName=""Bd"" Property=""Opacity"" Value=""0.7""/></Trigger>
            <Trigger Property=""IsEnabled"" Value=""False""><Setter Property=""Opacity"" Value=""0.45""/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Küçük simge düğmesi -->
  <Style x:Key=""BtnIcon"" TargetType=""Button"">
    <Setter Property=""OverridesDefaultStyle"" Value=""True""/>
    <Setter Property=""Cursor"" Value=""Hand""/>
    <Setter Property=""Foreground"" Value=""{StaticResource MutedBrush}""/>
    <Setter Property=""Width"" Value=""32""/>
    <Setter Property=""Height"" Value=""32""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Button"">
          <Border x:Name=""Bd"" Background=""Transparent"" CornerRadius=""8"">
            <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""
                              TextElement.Foreground=""{TemplateBinding Foreground}""/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""Bd"" Property=""Background"" Value=""#2EFFFFFF""/>
              <Setter Property=""Foreground"" Value=""{StaticResource TextBrush}""/>
            </Trigger>
            <Trigger Property=""IsPressed"" Value=""True""><Setter TargetName=""Bd"" Property=""Opacity"" Value=""0.7""/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Soldaki gezinme düğmeleri -->
  <Style x:Key=""NavItem"" TargetType=""RadioButton"">
    <Setter Property=""OverridesDefaultStyle"" Value=""True""/>
    <Setter Property=""Cursor"" Value=""Hand""/>
    <Setter Property=""Foreground"" Value=""{StaticResource MutedBrush}""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""RadioButton"">
          <Grid>
            <Border x:Name=""Bd"" Background=""Transparent"" CornerRadius=""10"" Padding=""14,10,12,10"" Margin=""0,2"">
              <ContentPresenter VerticalAlignment=""Center"" TextElement.Foreground=""{TemplateBinding Foreground}""/>
            </Border>
            <Border x:Name=""Bar"" Width=""3"" Height=""18"" CornerRadius=""2"" Background=""{StaticResource AccentBrush}""
                    HorizontalAlignment=""Left"" VerticalAlignment=""Center"" Margin=""3,0,0,0"" Visibility=""Collapsed""/>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""Bd"" Property=""Background"" Value=""#12FFFFFF""/>
              <Setter Property=""Foreground"" Value=""{StaticResource TextBrush}""/>
            </Trigger>
            <Trigger Property=""IsChecked"" Value=""True"">
              <Setter TargetName=""Bd"" Property=""Background"" Value=""#26D97757""/>
              <Setter TargetName=""Bar"" Property=""Visibility"" Value=""Visible""/>
              <Setter Property=""Foreground"" Value=""{StaticResource TextBrush}""/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Açma/kapama anahtarı -->
  <Style x:Key=""Toggle"" TargetType=""CheckBox"">
    <Setter Property=""OverridesDefaultStyle"" Value=""True""/>
    <Setter Property=""Cursor"" Value=""Hand""/>
    <Setter Property=""VerticalAlignment"" Value=""Center""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""CheckBox"">
          <Border x:Name=""Track"" Width=""42"" Height=""24"" CornerRadius=""12"" Background=""#43434D"">
            <Ellipse x:Name=""Knob"" Width=""18"" Height=""18"" Fill=""White"" HorizontalAlignment=""Left"" Margin=""3,0,0,0""/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsChecked"" Value=""True"">
              <Setter TargetName=""Track"" Property=""Background"" Value=""{StaticResource AccentBrush}""/>
              <Setter TargetName=""Knob"" Property=""HorizontalAlignment"" Value=""Right""/>
              <Setter TargetName=""Knob"" Property=""Margin"" Value=""0,0,3,0""/>
            </Trigger>
            <Trigger Property=""IsEnabled"" Value=""False""><Setter Property=""Opacity"" Value=""0.45""/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Metin kutusu -->
  <Style TargetType=""TextBox"">
    <Setter Property=""Background"" Value=""{StaticResource FieldBrush}""/>
    <Setter Property=""Foreground"" Value=""{StaticResource TextBrush}""/>
    <Setter Property=""CaretBrush"" Value=""{StaticResource TextBrush}""/>
    <Setter Property=""SelectionBrush"" Value=""{StaticResource AccentBrush}""/>
    <Setter Property=""BorderBrush"" Value=""{StaticResource LineBrush}""/>
    <Setter Property=""BorderThickness"" Value=""1""/>
    <Setter Property=""Padding"" Value=""10,7""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""TextBox"">
          <Border x:Name=""Bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}""
                  BorderThickness=""{TemplateBinding BorderThickness}"" CornerRadius=""9"">
            <ScrollViewer x:Name=""PART_ContentHost"" Padding=""{TemplateBinding Padding}""/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""Bd"" Property=""BorderBrush"" Value=""{StaticResource AccentBrush}""/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- İnce, koyu kaydırma çubuğu (dikey) -->
  <Style TargetType=""ScrollBar"">
    <Setter Property=""Background"" Value=""Transparent""/>
    <Setter Property=""Width"" Value=""10""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""ScrollBar"">
          <Grid Background=""Transparent"">
            <Track x:Name=""PART_Track"" IsDirectionReversed=""True"">
              <Track.DecreaseRepeatButton>
                <RepeatButton Command=""ScrollBar.PageUpCommand"" Opacity=""0"" IsTabStop=""False"" Focusable=""False""/>
              </Track.DecreaseRepeatButton>
              <Track.IncreaseRepeatButton>
                <RepeatButton Command=""ScrollBar.PageDownCommand"" Opacity=""0"" IsTabStop=""False"" Focusable=""False""/>
              </Track.IncreaseRepeatButton>
              <Track.Thumb>
                <Thumb>
                  <Thumb.Template>
                    <ControlTemplate TargetType=""Thumb"">
                      <Border Margin=""2"" CornerRadius=""3"" Background=""#4A4A55""/>
                    </ControlTemplate>
                  </Thumb.Template>
                </Thumb>
              </Track.Thumb>
            </Track>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType=""ToolTip"">
    <Setter Property=""Background"" Value=""#2A2A31""/>
    <Setter Property=""Foreground"" Value=""{StaticResource TextBrush}""/>
    <Setter Property=""BorderBrush"" Value=""{StaticResource LineBrush}""/>
    <Setter Property=""Padding"" Value=""9,6""/>
    <Setter Property=""FontSize"" Value=""12""/>
  </Style>

  <!-- Sağ tık menüsü (profil kutucukları için) -->
  <Style x:Key=""CtxMenu"" TargetType=""ContextMenu"">
    <Setter Property=""OverridesDefaultStyle"" Value=""True""/>
    <Setter Property=""HasDropShadow"" Value=""True""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""ContextMenu"">
          <Border Background=""#FA26272D"" BorderBrush=""#33FFFFFF"" BorderThickness=""1"" CornerRadius=""8"" Padding=""4"">
            <StackPanel IsItemsHost=""True""/>
          </Border>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key=""CtxItemNormal"" TargetType=""MenuItem"">
    <Setter Property=""OverridesDefaultStyle"" Value=""True""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""MenuItem"">
          <Border x:Name=""Bd"" Background=""Transparent"" CornerRadius=""5"" Padding=""12,7"" MinWidth=""130"">
            <ContentPresenter ContentSource=""Header"" RecognizesAccessKey=""False"" TextElement.Foreground=""#FFEDEDF0"" TextElement.FontSize=""12.5""/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsHighlighted"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""#33FFFFFF""/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key=""CtxItemDanger"" TargetType=""MenuItem"">
    <Setter Property=""OverridesDefaultStyle"" Value=""True""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""MenuItem"">
          <Border x:Name=""Bd"" Background=""Transparent"" CornerRadius=""5"" Padding=""12,7"" MinWidth=""130"">
            <ContentPresenter ContentSource=""Header"" RecognizesAccessKey=""False"" TextElement.Foreground=""#FFFF7B72"" TextElement.FontSize=""12.5""/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsHighlighted"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""#33FFFFFF""/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
</ResourceDictionary>";
        return x.Replace("@AccentHover", AccentHoverHex)
                .Replace("@AccentPress", AccentPressHex)
                .Replace("@Accent", AccentHex)
                .Replace("@CardHover", CardHoverHex)
                .Replace("@Card", CardHex)
                .Replace("@Bg", BgHex)
                .Replace("@Field", FieldHex)
                .Replace("@Line", LineHex)
                .Replace("@Text", TextHex)
                .Replace("@Muted", MutedHex)
                .Replace("@Danger", DangerHex);
    }

    public static Style Style(string key)
    {
        return (Style)Application.Current.FindResource(key);
    }
}
