using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Mimistrap.Core;

namespace Mimistrap.Views;

/// <summary>What opening Blimpstrap itself shows first: play, or go to the settings. The blimp is in the sky behind it.</summary>
public class StartWindow : Window
{
    /// <summary>The user picked "Launch Roblox".</summary>
    public bool Play { get; private set; }
    /// <summary>The settings window is open and takes over.</summary>
    public bool WentOn { get; private set; }

    /// <param name="openSettings">Makes the settings window.</param>
    public StartWindow(Settings settings, Func<Window> openSettings)
    {
        Title = "Blimpstrap";
        Icon = Loaders.IconLibrary.Load("mimistrap");
        (Width, Height) = (680, 460);
        Background = Brushes.Black;
        ResizeMode = ResizeMode.CanMinimize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ThemeMode = ThemeMode.Dark; global::Mimistrap.Views.Look.Tint(Resources); // the sky is dark, so the buttons must be too

        var sky = new Sky(Width, Height, settings.SkyPalette, 230) { Power = 0.4 };
        sky.Shade(0.15, 0.62);
        sky.Blimp.Margin = new Thickness(0, 0, 0, 150);

        var name = new TextBlock { Text = "Blimpstrap", FontSize = 40, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center };
        var play = Choice("\uE768", "Launch Roblox", () => { Play = true; Close(); }, accent: true);
        play.IsDefault = true;
        var options = Choice("\uE713", "Open settings", () =>
        {
            var next = Ui.InFront(openSettings());
            WentOn = true;
            next.Show(); // before this one goes, so the desktop doesn't flash through
            Close();
        });
        var buttons = Ui.Across(play, options);
        buttons.HorizontalAlignment = HorizontalAlignment.Center;
        buttons.Margin = new Thickness(0, 18, 0, 0);
        var version = new TextBlock
        {
            Text = "Version " + typeof(App).Assembly.GetName().Version!.ToString(3), FontSize = 12, Foreground = new SolidColorBrush(Color.FromArgb(190, 255, 255, 255)),
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0),
        };
        var front = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 26), Children = { name, buttons, version } };
        Content = new Grid { Children = { sky, front } };
        Chrome.Attach(this, light: true);
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };

        if (!settings.OpeningScene || !global::Mimistrap.Views.Look.Moves) return;
        // the buttons work right away, only the blimp still has to arrive
        var fly = new TranslateTransform(-Width / 2 - 230, 40);
        sky.Blimp.RenderTransform = fly;
        ContentRendered += (_, _) =>
        {
            var arrive = new DoubleAnimation(0, TimeSpan.FromMilliseconds(950)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            fly.BeginAnimation(TranslateTransform.XProperty, arrive);
            fly.BeginAnimation(TranslateTransform.YProperty, arrive);
        };
    }

    private static Button Choice(string glyph, string text, Action click, bool accent = false)
    {
        var b = Ui.Button("", click, accent);
        var icon = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 16, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        b.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { icon, new TextBlock { Text = text, FontSize = 15, VerticalAlignment = VerticalAlignment.Center } } };
        (b.Width, b.Height) = (200, 46);
        AutomationProperties.SetName(b, text);
        return b;
    }
}
