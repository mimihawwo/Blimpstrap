using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Mimistrap.Core;
using static Mimistrap.Core.RobloxSettings;

namespace Mimistrap.Views.Pages;

/// <summary>What Roblox itself has under Esc, Settings. Writes to Roblox's own file at once, so there is nothing to save.</summary>
public class RobloxSettingsPage : SettingsPage
{
    public override string Title => "Roblox settings";
    public override string Group => "Roblox";
    public override string Glyph => "\uE9E9";

    private readonly TextBlock _state = Ui.Text("");
    private readonly List<Action<RobloxSettings>> _fill = new();
    private readonly CheckBox _lock = Switch("Keep these settings");
    private readonly Button _restore;
    private const string QualityText = "1 is the fastest and 10 looks best.";
    private readonly SettingRow _quality;
    private bool _filling;

    private readonly ComboBox _bar;
    private readonly SettingRow _barRow;
    private readonly EnginePreset _barPreset = EnginePresets.All.First(p => p.Id == "title-bar");

    public RobloxSettingsPage(Settings settings, FlagEditor editor) : base(settings, "The settings from Roblox's own Esc menu, without starting a game. They count for every launcher and work without Fleasion.")
    {
        _state.TextWrapping = TextWrapping.Wrap;
        _state.Margin = new Thickness(0, 4, 0, 0);
        Add(_state);

        Section("Picture");
        List<(string, string)> rates = [("-1", "Roblox's default (60)"), .. new[] { 30, 60, 75, 90, 120, 144, 165, 180, 240, 360 }.Select(n => ($"{n}", $"{n} FPS")), ("9999", "No limit")];
        Pick(FrameRate, "Frame rate limit", "Roblox's own menu stops at 240. Going higher makes the PC work harder, and some games can act up.", rates, "fps unlocker cap framerate", v => $"{v} FPS");
        _quality = Slide(Quality, "Graphics quality", QualityText, 0, 10, 1, v => v == 0 ? "Automatic" : $"{v:0}", "level render automatic 21")
            .Help("Roblox's own menu always has 10 steps. For all 21 levels, use Graphics quality on the Fast Flags page.");
        Flip(Fullscreen, "Start in fullscreen", "The same as pressing F11.", "f11 screen");
        Flip(Statistics, "Performance numbers", "Shows memory, processor, graphics card and ping at the top of the screen.", "stats fps counter ping shift f5");

        _bar = new ComboBox { MinWidth = 190, ItemsSource = _barPreset.Options.Select(o => o.Label).ToList() };
        _bar.SelectionChanged += (_, _) =>
        {
            if (_filling || _bar.SelectedIndex < 0) return;
            editor.Remember();
            _barPreset.Set(Settings.FastFlags, _bar.SelectedIndex);
        };
        _barRow = Row(_barPreset.Title, "", _bar, _barPreset.Keywords + " fleasion").Help("This is a hidden switch in Roblox and not one of its settings. It needs Fleasion, and the Save button below.");

        Section("Sound and control");
        Slide(Volume, "Volume", "Roblox's own volume.", 0, 1, 0.05, v => $"{v:P0}", "sound audio master mute");
        Slide(MouseSensitivity, "Mouse sensitivity", "How fast the camera turns.", 0.1, 4, 0.05, v => v.ToString("0.00", CultureInfo.InvariantCulture), "camera speed sens");
        Flip(InvertCamera, "Invert the camera", "Moving the mouse up looks down.", "y axis");

        Section("Menus and comfort");
        Pick(TextSize, "Text size", "For Roblox's own menus, chat and player list.", [("1", "Normal"), ("2", "Large"), ("3", "Larger"), ("4", "Largest")], "font big accessibility");
        Slide(Transparency, "Menu see-through", "0% makes the dark menu backgrounds solid.", 0, 1, 0.1, v => $"{v:P0}", "transparency ui background opacity");
        Flip(ReducedMotion, "Less motion", "Fewer moving effects in Roblox's menus.", "animation accessibility");
        Flip(VR, "VR headset", "Turn off when Roblox opens in a headset you don't want to use.", "virtual reality");

        Section("The file");
        _lock.Click += (_, _) => Change(() => Locked = _lock.IsChecked == true);
        Row("Keep these settings", "Locks the file, so nothing you change inside Roblox is remembered. You can still change things here.", _lock, "read-only lock");
        _restore = Ui.Button("Put back", () =>
        {
            if (Ui.Confirm("Put back Roblox's settings as they were before your first change here?")) Change(RestoreOriginal);
        });
        Row("Undo everything", "Goes back to the file from before your first change here.", _restore, "reset backup restore original");
    }

    private static CheckBox Switch(string name)
    {
        var box = new CheckBox { Style = (Style)Application.Current.Resources["Switch"] };
        AutomationProperties.SetName(box, name);
        return box;
    }

    private void Flip(RobloxSetting s, string title, string description, string keywords)
    {
        var box = Switch(title);
        box.Click += (_, _) => Change(() => Set(s, box.IsChecked == true));
        _fill.Add(now => box.IsChecked = now.On(s));
        Row(title, description, box, keywords);
    }

    private void Pick(RobloxSetting s, string title, string description, List<(string Value, string Label)> options, string keywords, Func<string, string>? other = null)
    {
        var combo = new ComboBox { MinWidth = 190 };
        AutomationProperties.SetName(combo, title);
        var shown = options;
        combo.SelectionChanged += (_, _) => { if (!_filling && combo.SelectedIndex >= 0) Change(() => Set(s, shown[combo.SelectedIndex].Value)); };
        _fill.Add(now =>
        {
            // a value set somewhere else gets its own line, so the page never shows something untrue
            var value = now.Get(s);
            shown = options.Any(o => o.Value == value) ? options : [.. options, (value, other?.Invoke(value) ?? value)];
            combo.ItemsSource = shown.Select(o => o.Label).ToList();
            combo.SelectedIndex = shown.FindIndex(o => o.Value == value);
        });
        Row(title, description, combo, keywords + " " + string.Join(' ', options.Select(o => o.Label)));
    }

    private SettingRow Slide(RobloxSetting s, string title, string description, double min, double max, double step, Func<double, string> show, string keywords)
    {
        var slider = new Slider { Width = 180, Minimum = min, Maximum = max, TickFrequency = step, IsSnapToTickEnabled = true, SmallChange = step, LargeChange = step * 2, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(slider, title);
        var text = Ui.Muted("");
        text.Width = 66;
        text.TextAlignment = TextAlignment.Right;
        text.VerticalAlignment = VerticalAlignment.Center;
        // the file is written once the slider rests, not at every step on the way
        var rest = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        rest.Tick += (_, _) => { rest.Stop(); Change(() => Set(s, slider.Value)); };
        slider.ValueChanged += (_, e) => { text.Text = show(e.NewValue); if (!_filling) { rest.Stop(); rest.Start(); } };
        _fill.Add(now => { if (rest.IsEnabled) return; slider.Value = now.Number(s); text.Text = show(now.Number(s)); });
        return Row(title, description, Ui.Across(slider, text), keywords);
    }

    private void Change(Action write)
    {
        // Roblox writes its own values when it closes, so a change made now would be lost without a word
        if (LaunchController.RunningClients() > 0) Ui.Warn("Roblox is open and would write its own settings over this one when it closes. Close Roblox first, then change it here.");
        else Ui.Try(write);
        OnShown();
    }

    public override void OnShown()
    {
        _filling = true;
        try
        {
            bool fleasion = Core.Fleasion.IsInstalled && Settings.FleasionMode != "Off";
            _bar.IsEnabled = fleasion || Screenshots.Active;
            _bar.SelectedIndex = _barPreset.Current(Settings.FastFlags);
            _barRow.Description = _barPreset.Description + (fleasion ? "" : " Needs Fleasion.");
            var now = Load();
            foreach (var fill in _fill) fill(now);
            _lock.IsChecked = Locked;
            _quality.Description = Settings.FastFlags["DFIntDebugFRMQualityLevelOverride"] is { } level
                ? $"The Fast Flags page holds it at level {Flags.Text(level)} of 21, so this slider does nothing right now." : QualityText;
            _restore.IsEnabled = HasBackup;
            _state.Text = LaunchController.RunningClients() > 0 ? "Roblox is open. Close it before you change something here."
                : Exists ? "Changes count at once, from the next time Roblox starts. There is nothing to save."
                : "Roblox hasn't made its settings file yet, so these are its defaults. Your first change makes the file.";
        }
        catch (Exception ex)
        {
            Logger.Write(ex, "Roblox's settings could not be read");
            _state.Text = "Roblox's settings file can't be read: " + ex.Message;
        }
        finally { _filling = false; }
    }
}
