using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Mimistrap.Loaders;

/// <summary>Shared drawing and input for the fixed-size launcher designs. All measurements are in DIPs.</summary>
internal abstract class StyledLoader : LoaderWindow
{
    private static readonly ControlTemplate ButtonTemplate = (ControlTemplate)Application.LoadComponent(
        new Uri("/Blimpstrap;component/Loaders/LoaderButton.xaml", UriKind.Relative));

    private readonly Canvas _panel = new();
    private readonly TextBlock _channel = new() { IsHitTestVisible = false }, _version = new() { IsHitTestVisible = false, TextAlignment = TextAlignment.Right };
    protected TextBlock Status { get; } = new() { TextTrimming = TextTrimming.CharacterEllipsis };
    protected LoaderRail Rail { get; } = new();

    protected StyledLoader(LoaderOptions options, int width, int height, Brush background,
        bool caption = false, int radius = 0, Brush? outline = null) : base(options)
    {
        ThemeMode = ThemeMode.None;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        UseLayoutRounding = SnapsToDevicePixels = true;
        FontFamily = new FontFamily("Segoe UI");
        Foreground = Brushes.Black;
        Background = background;
        if (!caption)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = radius > 0;
            if (AllowsTransparency) Background = Brushes.Transparent;
            MouseLeftButtonDown += (_, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed) DragMove();
            };
        }

        _panel.Width = width;
        _panel.Height = height;
        Content = _panel;
        Place(new Border
        {
            Background = background, CornerRadius = new CornerRadius(radius),
            BorderBrush = outline, BorderThickness = new Thickness(outline is null ? 0 : 1)
        }, 0, 0, width, height);
        if (options.ShowBuild)
            Loaded += (_, _) => PlaceBuild();
        AutomationProperties.SetLiveSetting(Status, AutomationLiveSetting.Polite);
        Closed += (_, _) => Rail.Stop();
    }

    /// <summary>Distance of the build details from the top, for styles with something else up there.</summary>
    protected int BuildTop { get; init; } = 5;
    protected Brush? BuildColor { get; init; }

    private void PlaceBuild()
    {
        foreach (var (text, x) in new[] { (_channel, 10), (_version, (int)_panel.Width / 2) })
        {
            if (text.Parent is not null) continue;
            text.FontSize = 11;
            text.FontFamily = new FontFamily("Segoe UI");
            text.Foreground = BuildColor ?? Status.Foreground;
            text.Opacity = 0.7;
            Place(text, x, BuildTop, (int)_panel.Width / 2 - 10, 16);
        }
    }

    public override void SetBuild(string channel, string version) => (_channel.Text, _version.Text) = (channel, version);

    /// <summary>The drawing without its window, for showing inside another page. The window is never opened.</summary>
    public virtual FrameworkElement TakeDrawing()
    {
        if (Options.ShowBuild) PlaceBuild();
        Content = null;
        System.Windows.Documents.TextElement.SetForeground(_panel, Foreground);
        System.Windows.Documents.TextElement.SetFontFamily(_panel, FontFamily);
        System.Windows.Documents.TextElement.SetFontSize(_panel, FontSize);
        return _panel;
    }

    protected static SolidColorBrush ColorBrush(int rgb) =>
        new(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));

    protected void Place(FrameworkElement element, int x, int y, int width, int height)
    {
        element.Width = width;
        element.Height = height;
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        _panel.Children.Add(element);
    }

    protected Image AppIcon()
    {
        var image = new Image { Source = Options.Icon, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        return image;
    }

    protected void Logo(FrameworkElement logo, int x, int y, int size)
    {
        Place(logo, x, y, size, size);
        if (!Options.Spin || !SystemParameters.ClientAreaAnimation) return;

        var rotation = new RotateTransform();
        logo.RenderTransformOrigin = new Point(0.5, 0.5);
        logo.RenderTransform = rotation;
        rotation.BeginAnimation(RotateTransform.AngleProperty,
            // timed from the 2017-2022 loading screen: one turn in two seconds, almost still at both ends
            new DoubleAnimation(0, 360, TimeSpan.FromSeconds(2))
            { RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } });
        Closed += (_, _) => rotation.BeginAnimation(RotateTransform.AngleProperty, null);
    }

    protected Button Cancel(Brush background, Brush foreground, double fontSize, Brush? outline = null)
    {
        var button = new Button
        {
            Content = "Cancel", Template = ButtonTemplate, FocusVisualStyle = null,
            FontFamily = FontFamily, FontSize = fontSize, FontWeight = FontWeights.Normal,
            Background = background, Foreground = foreground, BorderBrush = outline,
            BorderThickness = new Thickness(outline is null ? 0 : 1)
        };
        button.Click += (_, _) => RequestCancel();
        return button;
    }

    protected void Track(int x, int y, int width, int height, Brush? background = null,
        Brush? fill = null, int radius = 0)
    {
        var corners = new CornerRadius(radius);
        Rail.SetLayers(
            new Border { Background = background ?? ColorBrush(0xE4E4E4), CornerRadius = corners },
            new Border { Background = fill ?? ColorBrush(0x0C7A0C), CornerRadius = corners });
        if (background is null)
            Rail.Children.Add(new Border { BorderBrush = ColorBrush(0xBCBCBC), BorderThickness = new Thickness(1) });
        Place(Rail, x, y, width, height);
    }

    public override void SetStatus(string text)
    {
        if (Status.Text == text) return;
        Status.Text = text;
        Status.ToolTip = text;
        if (AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
            UIElementAutomationPeer.CreatePeerForElement(Status)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    public override void SetProgress(double? value) => Rail.SetProgress(value);
}
