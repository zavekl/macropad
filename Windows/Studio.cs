using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;

namespace MPAD;

static class Studio
{
    public static readonly Brush Background = Ink("#080A14"), Surface = Ink("#101625"),
        Raised = Ink("#171F32"), Edge = Ink("#2A3955"), Blue = Ink("#67E5FF"),
        Text = Ink("#EDF5FF"), Pale = Ink("#A4ABC4"), Green = Ink("#7EF6C8"),
        BlueLight = Ink("#B5F1FF"), Signal = Gradient("#265886", "#183450", 80);

    public static readonly Brush Glass = Gradient("#161F34", "#0D1424", 80);

    public static readonly Brush Backdrop = new RadialGradientBrush
    {
        Center = new Point(0.34, 0.52), GradientOrigin = new Point(0.34, 0.52),
        RadiusX = 0.72, RadiusY = 0.89,
        GradientStops = new GradientStopCollection
        {
            new(Color.FromRgb(19, 27, 55), 0), new(Color.FromRgb(8, 10, 20), 1)
        }
    };

    public static Brush Ink(string hex)
    {
        var brush = (Brush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }

    public static Brush Gradient(string start, string end, double angle)
    {
        var brush = new LinearGradientBrush(((SolidColorBrush)Ink(start)).Color, ((SolidColorBrush)Ink(end)).Color, angle);
        brush.Freeze();
        return brush;
    }
    public static readonly Uri LogoUri = new("pack://application:,,,/MPAD;component/MPAD.ico");
    public static readonly ImageSource Logo = BitmapFrame.Create(LogoUri);

    public static TextBlock Label(string value, double size = 14, Brush? color = null, bool bold = false) =>
        new() { Text = value, FontSize = size, Foreground = color ?? Text, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };

    public static TextBlock Mono(string value, double size, Brush? color = null) =>
        new() { Text = value, FontSize = size, Foreground = color ?? Pale, FontFamily = new FontFamily("Consolas") };

    public static UIElement BrandMark()
    {
        var face = new Path
        {
            Data = Geometry.Parse("M 2,22 L 2,3 6,3 13,12 20,3 24,3 24,22 19,22 19,11 13,18 7,11 7,22 Z M 27,18 L 31,18 31,22 27,22 Z"),
            Fill = Gradient("#CAF9FF","#489BFF",55), Stretch = Stretch.Uniform,
            Width = 29, Height = 22
        };
        return new Border
        {
            Child = face, Width = 40, Height = 32, CornerRadius = new CornerRadius(10),
            Background = Gradient("#1C2C50","#101A33",80),
            BorderBrush = Ink("#354C76"), BorderThickness = new Thickness(1),
            Margin = new Thickness(0,0,10,0)
        };
    }

    public static Button Button(string value, Action action, Brush? fill = null, Brush? ink = null, double radius = 8)
    {
        var button = new Button
        {
            Content = value, Foreground = ink ?? Text, Background = fill ?? Raised,
            BorderBrush = Edge, Padding = new Thickness(12, 8, 12, 8), Cursor = Cursors.Hand,
            HorizontalContentAlignment = HorizontalAlignment.Center
        };
        var border = new FrameworkElementFactory(typeof(Border), "ButtonShell");
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetBinding(FrameworkElement.HorizontalAlignmentProperty, new System.Windows.Data.Binding("HorizontalContentAlignment") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        content.SetBinding(TextElement.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.AppendChild(content);
        var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BorderBrushProperty, Blue, "ButtonShell"));
        template.Triggers.Add(hover);
        var focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty, Blue, "ButtonShell"));
        template.Triggers.Add(focus);
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.47));
        template.Triggers.Add(disabled);
        button.Template = template;
        button.Click += (_, _) => action();
        return button;
    }

    public static Border Panel(UIElement child, double padding = 18) => new()
    {
        Child = child, Background = Glass, BorderBrush = Edge, BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(18), Padding = new Thickness(padding)
    };

    public static void Frame(Window window, UIElement content, bool primary = false)
    {
        window.WindowStyle = WindowStyle.None;
        window.ResizeMode = primary ? ResizeMode.CanResize : ResizeMode.NoResize;
        window.Background = Background;
        window.Foreground = Text;
        window.FontFamily = new FontFamily("Segoe UI Variable, Segoe UI");
        window.FontSize = 14;
        window.Icon = Logo;
        window.Resources[typeof(ScrollBar)] = ScrollbarStyle();
        WindowChrome.SetWindowChrome(window, new WindowChrome
        {
            CaptionHeight = 48, ResizeBorderThickness = new Thickness(primary ? 6 : 0),
            GlassFrameThickness = new Thickness(0), UseAeroCaptionButtons = false
        });
        var root = new DockPanel();
        var caption = CreateCaption(window, primary);
        DockPanel.SetDock(caption, Dock.Top);
        root.Children.Add(caption);
        root.Children.Add(content);
        window.Content = new Border { Child = root, Background = primary ? Backdrop : Background, BorderBrush = Edge, BorderThickness = new Thickness(1) };
    }

    static Style ScrollbarStyle() => (Style)System.Windows.Markup.XamlReader.Parse("""
        <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
               xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="ScrollBar">
          <Style.Resources>
            <Style x:Key="PageArea" TargetType="RepeatButton">
              <Setter Property="Focusable" Value="False"/>
              <Setter Property="Template">
                <Setter.Value><ControlTemplate TargetType="RepeatButton"><Border Background="Transparent"/></ControlTemplate></Setter.Value>
              </Setter>
            </Style>
          </Style.Resources>
          <Setter Property="Width" Value="11"/>
          <Setter Property="Template">
            <Setter.Value>
              <ControlTemplate TargetType="ScrollBar">
                <Border Background="#101625">
                  <Track Name="PART_Track" IsDirectionReversed="True" Orientation="Vertical">
                    <Track.DecreaseRepeatButton><RepeatButton Style="{StaticResource PageArea}" Command="ScrollBar.PageUpCommand"/></Track.DecreaseRepeatButton>
                    <Track.Thumb>
                      <Thumb><Thumb.Template>
                        <ControlTemplate TargetType="Thumb"><Border Background="#2A3955" CornerRadius="3" Margin="2,0"/></ControlTemplate>
                      </Thumb.Template></Thumb>
                    </Track.Thumb>
                    <Track.IncreaseRepeatButton><RepeatButton Style="{StaticResource PageArea}" Command="ScrollBar.PageDownCommand"/></Track.IncreaseRepeatButton>
                  </Track>
                </Border>
              </ControlTemplate>
            </Setter.Value>
          </Setter>
        </Style>
        """);

    static UIElement CreateCaption(Window window, bool primary)
    {
        var caption = new DockPanel { Height = 48, Background = Background, LastChildFill = true };
        DockPanel.SetDock(caption, Dock.Top);
        var commands = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 6, 5) };
        DockPanel.SetDock(commands, Dock.Right);
        if (primary)
        {
            Add("−", "Réduire", () => SystemCommands.MinimizeWindow(window));
            Add("□", "Agrandir ou restaurer", () =>
            {
                if (window.WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(window);
                else SystemCommands.MaximizeWindow(window);
            });
        }
        Add("×", primary ? "Masquer dans la zone de notification" : "Fermer", window.Close);
        caption.Children.Add(commands);
        var brand = new StackPanel
        {
            Margin = new Thickness(17, 0, 0, 0), Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };
        brand.Children.Add(BrandMark());
        var wordmark = primary ? Mono("M’PAD",16,BlueLight) : Label(window.Title,15,Text,true);
        wordmark.VerticalAlignment = VerticalAlignment.Center;
        brand.Children.Add(wordmark);
        caption.Children.Add(brand);
        return new Border { Child = caption, BorderBrush = Edge, BorderThickness = new Thickness(0, 0, 0, 1) };

        void Add(string glyph, string title, Action run)
        {
            var button = Button(glyph, run, Background);
            button.Width = 37;
            button.Padding = new Thickness(0);
            button.BorderBrush = Background;
            button.FontSize = 17;
            button.ToolTip = title;
            AutomationProperties.SetName(button, title);
            WindowChrome.SetIsHitTestVisibleInChrome(button, true);
            commands.Children.Add(button);
        }
    }
}
