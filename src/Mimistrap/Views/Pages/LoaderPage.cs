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

    private readonly StackPanel _byScene, _byStyle;
    private readonly PreviewPicker _colours = new("Colours");
    private readonly SettingRow _colors, _time, _title, _spin, _icon;

    public LoaderPage(Settings settings) : base(settings, "How Blimpstrap and its launch window look.")
    {
        Section("Blimpstrap");
        Choice("Theme", "", new[] { ("System", "Same as Windows"), ("Light", "Light"), ("Dark", "Dark") },
            () => Settings.Theme, v => { Settings.Theme = v; Ui.ApplyTheme(v); ShowColours(); }, "dark mode light");
        _colours.Chosen += v => { Settings.AppColours = v!; Ui.ApplyTheme(Settings.Theme, v); ShowColours(); };
        Row("Colours", "", _colours, "theme background accent " + string.Join(' ', AppColours.All.Select(c => c.Name)));
        PictureRow();
        Toggle("Opening scene", "The blimp flies in when this window opens.", () => Settings.OpeningScene, v => { Settings.OpeningScene = v; Arrange(); }, "splash loading screen animation intro")
            .Help("A click or any key skips it.");
        _byScene = Add(new StackPanel());

        Section("Launch window", "The window you see while Roblox updates and starts.");
        Choice("Style", "", LoaderCatalog.All.Select(s => (s.Id, $"{s.Name} ({s.Era})")),
            () => Settings.LoaderStyle, v => { Settings.LoaderStyle = v; Arrange(); }, "bootstrapper loader legacy classic year")
            .Help("The years in brackets are when Roblox looked like that.");
        _byStyle = Add(new StackPanel());
        _colors = Choice("Sky colours", "", Sky.Palettes.Select(p => (p.Id, p.Name)),
            () => Settings.SkyColors, v => Settings.SkyColors = v, "gradient background color blimp");
        _time = Toggle("Sky follows the time of day", "Morning, day, sunset and night, by your PC's clock.",
            () => Settings.SkyFollowsTime, v => { Settings.SkyFollowsTime = v; Arrange(); }, "real time clock sky colours color blimp");
        Row("Preview", "", Ui.Button("Preview", Preview, accent: true), "test bootstrapper")
            .Help("Shows the launch window with your choices, also unsaved ones. Nothing is downloaded or started.");
        _icon = Row("Icon", "",
            IconPicker.Create(Settings.LoaderIcon, Settings.LoaderIconPath, out _, (id, path) => { Settings.LoaderIcon = id; Settings.LoaderIconPath = path; }), "logo bootstrapper title bar");

        Section("Customisation");
        _title = Input("Title", "The name on the launch window.", () => Settings.LoaderTitle, v => Settings.LoaderTitle = v, 190, "name identity");
        _spin = Toggle("Spin the logo", "", () => Settings.LoaderSpin, v => Settings.LoaderSpin = v, "animation")
            .Help("It turns like the old Roblox loading screen (2017–2022).");
        Choice("Show the Roblox build", "", [("Off", "Off"), ("Number", "Number (0.751.0.…)"), ("Name", "Name (version-c1f9…)")],
            () => !Settings.LoaderShowBuild ? "Off" : Settings.LoaderBuildName ? "Name" : "Number",
            v => (Settings.LoaderShowBuild, Settings.LoaderBuildName) = (v != "Off", v == "Name"), "production version channel details hash guid")
            .Help("Small text in the corners of the launch window: the release channel on the left and the build on the right.");
        SoundRow();
        Arrange();
    }

    private void ShowColours() => _colours.Show(AppColours.All.Select(c => new PreviewChoice(c.Id, c.Name, () => c.Picture(Look.Dark))).ToList(), AppColours.Get(Settings.AppColours).Id);

    public override void OnShown() { base.OnShown(); ShowColours(); }

    /// <summary>A picture behind the settings, and how strong it is.</summary>
    private void PictureRow()
    {
        (SettingRow strength, Button remove) = (null!, null!);
        remove = Ui.Button("Remove", () => { Settings.AppPicture = null; Changed(); });
        void Changed()
        {
            strength.Shown = Settings.AppPicture is not null;
            remove.IsEnabled = Settings.AppPicture is not null;
            (System.Windows.Window.GetWindow(this) as MainWindow)?.ShowPicture();
        }
        Row("Background picture", "Your own picture behind these pages.", Ui.Across(Ui.Button("Choose picture", () =>
        {
            var dlg = new OpenFileDialog { Title = "Choose a background", Filter = "Pictures (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp" };
            if (dlg.ShowDialog() == true) Ui.Try(() => { Settings.AppPicture = AddPicture(dlg.FileName); Changed(); });
        }), remove), "wallpaper image custom theme");
        strength = Slide("Picture strength", "", 0.1, 0.9, 0.05, () => Settings.AppPictureStrength, v => { Settings.AppPictureStrength = Math.Round(v, 2); (System.Windows.Window.GetWindow(this) as MainWindow)?.ShowPicture(); }, v => $"{v:P0}", "opacity transparency background");
        strength.Shown = Settings.AppPicture is not null;
        remove.IsEnabled = Settings.AppPicture is not null;
    }

    /// <summary>Keeps a copy, so the background stays when the original is moved. Throws when it is not a picture.</summary>
    public static string AddPicture(string file)
    {
        using (var check = File.OpenRead(file))
            try { _ = System.Windows.Media.Imaging.BitmapDecoder.Create(check, System.Windows.Media.Imaging.BitmapCreateOptions.DelayCreation, System.Windows.Media.Imaging.BitmapCacheOption.None).Frames[0].PixelWidth; }
            catch (Exception ex) when (ex is NotSupportedException or FileFormatException) { throw new InvalidDataException("This is not a picture that can be used."); }
        Directory.CreateDirectory(Paths.Base);
        var name = $"Background.{DateTime.Now:yyyyMMddHHmmss}{Path.GetExtension(file)}";
        File.Copy(file, Path.Combine(Paths.Base, name), true);
        return name;
    }

    /// <summary>Shows only what the chosen style uses. The sky rows are next to the thing that uses them; hidden settings keep their value.</summary>
    private void Arrange()
    {
        var style = LoaderCatalog.Get(Settings.LoaderStyle);
        bool sky = style.Shows(LoaderParts.Sky);
        var place = sky ? _byStyle : _byScene;
        if (_time.Parent != place)
            foreach (var row in new[] { _time, _colors })
            {
                ((Panel)row.Parent).Children.Remove(row);
                place.Children.Add(row);
            }
        _time.Shown = sky || Settings.OpeningScene;
        _colors.Shown = _time.Shown && !Settings.SkyFollowsTime;
        _colors.Description = !sky ? "For the opening scene." : Settings.OpeningScene ? "Also for the opening scene." : "";
        _icon.Shown = !sky; // the blimp is the picture there
        _title.Shown = style.Shows(LoaderParts.Title);
        _spin.Shown = style.Shows(LoaderParts.BigLogo);
    }

    private void SoundRow()
    {
        var name = new TextBox { Width = 170, IsReadOnly = true, Text = Path.GetFileName(Settings.LoaderSoundPath) ?? "" };
        var volume = new Slider { Width = 90, Minimum = 0, Maximum = 1, Value = Settings.LoaderSoundVolume, VerticalAlignment = System.Windows.VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(volume, "Launch sound volume");
        volume.ValueChanged += (_, e) => Settings.LoaderSoundVolume = Math.Round(e.NewValue, 2);
        Row("Launch sound", "Off unless you pick a file.", Ui.Across(name, volume,
            Ui.Button("Browse", () =>
            {
                var dlg = new OpenFileDialog { Title = "Choose a sound", Filter = "Sounds (*.mp3;*.wav;*.wma;*.m4a)|*.mp3;*.wav;*.wma;*.m4a" };
                if (dlg.ShowDialog() != true) return;
                Settings.LoaderSoundPath = dlg.FileName;
                name.Text = Path.GetFileName(dlg.FileName);
            }),
            Ui.Button("Remove", () => { Settings.LoaderSoundPath = null; name.Text = ""; })), "music audio startup volume")
            .Help("It stops when Roblox starts or you press Cancel.");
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
        w.SetBuild(LoaderCatalog.ChannelName(settings.Channel), LoaderCatalog.BuildText(settings));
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
