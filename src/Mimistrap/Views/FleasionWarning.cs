using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Mimistrap.Core;

namespace Mimistrap.Views;

/// <summary>The one thing that has to be read before Fleasion is used: it can cost the player their account.</summary>
public class FleasionWarning : Window
{
    private static readonly (string Title, string Text)[] Points =
    {
        ("Roblox does not allow this", "Fleasion changes what Roblox downloads. Old menus and blocked Fast Flags only work that way. Roblox can kick you, warn you or ban your account for it, even if you only change how your own screen looks."),
        ("If you get banned, that is on you", "You turn it on yourself, so a kick, a warning or a ban is your own responsibility. It is not the fault of Blimpstrap, of its makers, or of the makers of Fleasion."),
        ("Blimpstrap can't protect you from a ban", "It leaves Fleasion out while its makers call it broken, and after Roblox has kicked you. That lowers the risk, but it doesn't take it away."),
        ("It can see your Roblox login", "Fleasion sits between Roblox and its servers on this PC. It is made by other people. Blimpstrap downloads it only from their official GitHub page."),
    };

    private FleasionWarning()
    {
        Title = "Fleasion";
        Icon = Loaders.IconLibrary.Load("mimistrap");
        Width = 620;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;

        var red = Look.Solid(0xC42B3A);
        var head = new Border
        {
            Background = red, Padding = new Thickness(26, 18, 26, 18),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children = { White(Ui.Glyph("\uE7BA", 30)), White(Ui.Text("This can get your Roblox account banned", 22, FontWeights.SemiBold), new Thickness(16, 0, 0, 0)) },
            },
        };
        var body = new StackPanel { Margin = new Thickness(26, 6, 26, 20) };
        foreach (var (title, text) in Points)
        {
            var t = Ui.Text(title, 14, FontWeights.SemiBold);
            t.Margin = new Thickness(0, 14, 0, 2);
            body.Children.Add(t);
            body.Children.Add(Ui.Text(text, 13));
        }
        var safer = Ui.Text("Only use it with an account you can afford to lose.", 14, FontWeights.SemiBold);
        safer.Margin = new Thickness(0, 18, 0, 0);
        body.Children.Add(safer);

        var yes = Ui.Button("Turn on Fleasion", () => DialogResult = true, accent: true);
        yes.IsEnabled = false;
        var read = new CheckBox { Content = Ui.Text("I understand. If I get banned for using Fleasion, that is my own problem.", 13), Margin = new Thickness(0, 14, 0, 0) };
        read.Checked += (_, _) => yes.IsEnabled = true;
        read.Unchecked += (_, _) => yes.IsEnabled = false;
        body.Children.Add(read);
        var bar = Ui.Across(yes, new Button { Content = "No, leave it off", MinWidth = 84, IsCancel = true, IsDefault = true });
        bar.HorizontalAlignment = HorizontalAlignment.Right;
        bar.Margin = new Thickness(0, 20, 0, 0);
        body.Children.Add(bar);
        Content = new StackPanel { Children = { head, body } };
        SetResourceReference(BackgroundProperty, "SkyBrush");
        Chrome.Attach(this);
    }

    private static TextBlock White(TextBlock text, Thickness margin = default)
    {
        text.Foreground = Brushes.White;
        text.Margin = margin;
        text.VerticalAlignment = VerticalAlignment.Center;
        return text;
    }

    /// <summary>Turns Fleasion on, after the warning. Returns whether it is on.</summary>
    public static bool TurnOn(Settings settings, Window? owner)
    {
        if (!settings.FleasionAccepted)
        {
            var window = new FleasionWarning { WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner, Owner = owner };
            if ((owner is null ? Ui.InFront(window) : window).ShowDialog() != true) return false;
            settings.FleasionAccepted = true;
        }
        if (settings.FleasionMode == "Off") settings.FleasionMode = "Auto";
        return true;
    }

    /// <summary>
    /// Up to 0.10.4 Fleasion was on from the start and nobody was warned. Whoever uses it is asked once, at the next launch.
    /// </summary>
    public static void AskOnce(Settings settings)
    {
        if (settings.FleasionMode == "Off" || settings.FleasionAccepted) return;
        bool swaps = Fleasion.HasSwaps(), uses = swaps || settings.ActiveFastFlags.Any(f => FlagCatalog.Status(f.Key) == FlagStatus.Ignored);
        if (swaps) settings.FleasionVersion = "Official"; // skins are managed in its own window
        if (!uses || !TurnOn(settings, null)) settings.FleasionMode = "Off";
        try { settings.Save(); }
        catch (Exception ex) { Logger.Write(ex, "The answer about Fleasion could not be saved"); }
    }

    internal static FleasionWarning Sample() => new() { ShowActivated = false };
}
