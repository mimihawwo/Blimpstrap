using System.Windows.Controls;
using Microsoft.Win32;
using Mimistrap.Core;
using Mimistrap.Loaders;

namespace Mimistrap.Views.Pages;

public class LoaderPage : SettingsPage
{
    public override string Title => "Launch window";
    public override string Group => "Look";
    public override string Glyph => "\uE790";

    private LoaderWindow? _preview;

    public LoaderPage(Settings settings) : base(settings, "The window you see while Roblox updates and starts.")
    {
        Choice("Style", "The era each look comes from is in brackets.",
            LoaderCatalog.All.Select(s => (s.Id, $"{s.Name} ({s.Era})")),
            () => Settings.LoaderStyle, v => Settings.LoaderStyle = v, "bootstrapper loader legacy classic year");
        Row("Icon", "Also used in the title bar and taskbar.",
            IconPicker.Create(Settings.LoaderIcon, Settings.LoaderIconPath, out _, (id, path) => { Settings.LoaderIcon = id; Settings.LoaderIconPath = path; }), "logo bootstrapper");
        Input("Title", "The name on the launch window.", () => Settings.LoaderTitle, v => Settings.LoaderTitle = v, 190, "name identity");
        Toggle("Spin the logo", "Only for styles with a large logo.", () => Settings.LoaderSpin, v => Settings.LoaderSpin = v, "animation");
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

    private void Preview()
    {
        if (_preview is not null) { _preview.Activate(); return; }
        var w = _preview = LoaderCatalog.Create(Settings);
        var sound = StartupSound.Play(Settings);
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
        w.Closed += (_, _) => { timer.Stop(); sound?.Stop(); _preview = null; };
        w.Owner = System.Windows.Window.GetWindow(this);
        Step();
        w.Show();
        timer.Start();
    }
}
