using System.Windows.Controls;
using Microsoft.Win32;
using Mimistrap.Core;
using Mimistrap.Loaders;

namespace Mimistrap.Views.Pages;

public class LoaderPage : SettingsPage
{
    public override string Title => "Appearance";
    public override string Group => "Main";
    public override string Glyph => "\uE790";

    public LoaderPage(Settings settings) : base(settings, "How Blimpstrap and its launch window look.")
    {
        Section("Blimpstrap");
        Choice("Theme", "", new[] { ("System", "Same as Windows"), ("Light", "Light"), ("Dark", "Dark") },
            () => Settings.Theme, v => { Settings.Theme = v; Ui.ApplyTheme(v); }, "dark mode light");
        Toggle("Opening scene", "The blimp flies in when this window opens. Click to skip it.", () => Settings.OpeningScene, v => Settings.OpeningScene = v, "splash loading screen animation intro");

        Section("Launch window", "The window you see while Roblox updates and starts.");
        Choice("Style", "The era each look comes from is in brackets.",
            LoaderCatalog.All.Select(s => (s.Id, $"{s.Name} ({s.Era})")),
            () => Settings.LoaderStyle, v => Settings.LoaderStyle = v, "bootstrapper loader legacy classic year");
        Choice("Sky colours", "For the Blimp sky style, the opening scene and the About page.", Sky.Palettes.Select(p => (p.Id, p.Name)),
            () => Settings.SkyColors, v => Settings.SkyColors = v, "gradient background color blimp");
        Row("Icon", "Also used in the title bar and taskbar.",
            IconPicker.Create(Settings.LoaderIcon, Settings.LoaderIconPath, out _, (id, path) => { Settings.LoaderIcon = id; Settings.LoaderIconPath = path; }), "logo bootstrapper");
        Input("Title", "The name on the launch window.", () => Settings.LoaderTitle, v => Settings.LoaderTitle = v, 190, "name identity");
        Toggle("Spin the logo", "Turns like the old Roblox loading screen (2017–2022). Only for styles with a large logo.", () => Settings.LoaderSpin, v => Settings.LoaderSpin = v, "animation");
        Toggle("Show the Roblox build", "The release channel at the top left and the version at the top right.", () => Settings.LoaderShowBuild, v => Settings.LoaderShowBuild = v, "production version channel details");
        SoundRow();
        Row("Preview", "Uses your unsaved choices. Nothing is downloaded or started.", Ui.Button("Preview", Preview, accent: true), "test bootstrapper");
    }

    private void SoundRow()
    {
        var name = new TextBox { Width = 170, IsReadOnly = true, Text = Path.GetFileName(Settings.LoaderSoundPath) ?? "" };
        var volume = new Slider { Width = 90, Minimum = 0, Maximum = 1, Value = Settings.LoaderSoundVolume, VerticalAlignment = System.Windows.VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(volume, "Launch sound volume");
        volume.ValueChanged += (_, e) => Settings.LoaderSoundVolume = Math.Round(e.NewValue, 2);
        Row("Launch sound", "Off unless you pick a file. Stops when Roblox starts or you cancel.", Ui.Across(name, volume,
            Ui.Button("Browse", () =>
            {
                var dlg = new OpenFileDialog { Title = "Choose a sound", Filter = "Sounds (*.mp3;*.wav;*.wma;*.m4a)|*.mp3;*.wav;*.wma;*.m4a" };
                if (dlg.ShowDialog() != true) return;
                Settings.LoaderSoundPath = dlg.FileName;
                name.Text = Path.GetFileName(dlg.FileName);
            }),
            Ui.Button("Remove", () => { Settings.LoaderSoundPath = null; name.Text = ""; })), "music audio startup volume");
    }

    private void Preview() => LoaderPreview.Show(Settings, System.Windows.Window.GetWindow(this));
}

/// <summary>Opens the chosen launch window for a look. Used by the settings and the setup.</summary>
public static class LoaderPreview
{
    private static LoaderWindow? _open;

    public static void Show(Settings settings, System.Windows.Window? owner)
    {
        if (_open is not null) { _open.Activate(); return; }
        var w = _open = LoaderCatalog.Create(settings);
        w.SetBuild(LoaderCatalog.ChannelName(settings.Channel), State.Load().InstalledVersion ?? "0.751.0.7511602");
        var sound = StartupSound.Play(settings);
        // walk through the same stages as a real launch, then stay on the last one
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        int tick = 0;
        void Step()
        {
            if (tick < 20) { w.SetStatus("Preview: press Cancel to close"); w.SetProgress(null); }
            else if (tick <= 70) { w.SetStatus("Preview: installing Roblox..."); w.SetProgress((tick - 20) / 50.0); }
            else { w.SetStatus("Preview: press Cancel to close"); w.SetProgress(null); }
            tick++;
        }
        timer.Tick += (_, _) => Step();
        w.CancelRequested += () => w.CloseLoader();
        w.Closed += (_, _) => { timer.Stop(); sound?.Stop(); _open = null; };
        w.Owner = owner;
        Step();
        w.Show();
        timer.Start();
    }
}
