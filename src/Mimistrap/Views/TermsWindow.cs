using System.Windows;
using System.Windows.Controls;
using Mimistrap.Core;

namespace Mimistrap.Views;

/// <summary>Terms of use, shown once before anything else. After that no page repeats the warning.</summary>
public class TermsWindow : Window
{
    private static readonly (string Title, string Text)[] Terms =
    {
        ("You use this at your own risk", "Mods, Fleasion, ReShade, FastFlags and several Roblox windows change how Roblox runs or looks. Roblox can warn or ban accounts for this. If that happens, it is your own responsibility and not the fault of this launcher or its makers."),
        ("Not made by Roblox", "This is an unofficial launcher. It is not connected to Roblox Corporation. Roblox's own Terms of Use still apply to you."),
        ("No guarantees", "The launcher comes as it is. Roblox updates can break any feature at any time."),
        ("Your account stays yours", "The launcher never asks for your password and never sends your login anywhere except to Roblox."),
        ("Programs by other people", "BlimpShade (based on Luminex), Unishade and ReShade are made by others and have their own licences. RoShade presets, shaders and textures keep the licences of their authors."),
    };

    private TermsWindow(bool ask)
    {
        Title = "Terms of use";
        Icon = Loaders.IconLibrary.Load("mimistrap");
        Width = 620;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = ask ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;

        var body = new StackPanel { Margin = new Thickness(26, 20, 26, 20) };
        body.Children.Add(Ui.Text(ask ? "Before you start" : "Terms of use", 24, FontWeights.SemiBold));
        foreach (var (title, text) in Terms)
        {
            var t = Ui.Text(title, 14, FontWeights.SemiBold);
            t.Margin = new Thickness(0, 14, 0, 2);
            body.Children.Add(t);
            body.Children.Add(Ui.Text(text, 13));
        }
        var yes = Ui.Button(ask ? "I accept" : "Close", () => DialogResult = true, accent: true);
        yes.IsDefault = !ask; // accepting should be a click, not a stray Enter
        var bar = ask ? Ui.Across(yes, new Button { Content = "Exit", MinWidth = 84, IsCancel = true }) : Ui.Across(yes);
        bar.HorizontalAlignment = HorizontalAlignment.Right;
        bar.Margin = new Thickness(0, 22, 0, 0);
        body.Children.Add(bar);
        Content = body;
        SetResourceReference(BackgroundProperty, "SkyBrush");
        Chrome.Attach(this);
    }

    public static bool Ask(Settings settings)
    {
        if (settings.TermsAccepted) return true;
        if (Ui.InFront(new TermsWindow(ask: true)).ShowDialog() != true) return false;
        settings.TermsAccepted = true;
        settings.Save();
        return true;
    }

    public static void Read(Window owner) => new TermsWindow(ask: false) { Owner = owner }.ShowDialog();

    internal static TermsWindow Sample() => new(ask: true) { ShowActivated = false };
}
