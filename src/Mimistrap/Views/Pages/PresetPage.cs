using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

/// <summary>A page with settings that are stored as FastFlags. The flags are the only state, so rows always show what will be written.</summary>
public abstract class PresetPage : SettingsPage
{
    protected FlagEditor Editor { get; }
    private readonly List<(EnginePreset Preset, FrameworkElement Control)> _controls = new();
    private bool _refreshing;

    protected PresetPage(Settings settings, FlagEditor editor, string subtitle) : base(settings, subtitle) => Editor = editor;

    protected void AddPresets(string section)
    {
        foreach (var p in EnginePresets.All.Where(p => p.Section == section)) AddPreset(p);
    }

    private void AddPreset(EnginePreset p)
    {
        FrameworkElement control;
        if (p.IsSwitch)
        {
            var box = new CheckBox { Style = (Style)Application.Current.Resources["Switch"] };
            box.Checked += (_, _) => Set(p, 1);
            box.Unchecked += (_, _) => Set(p, 0);
            control = box;
        }
        else if (p.IsSlider) control = Steps(p);
        else
        {
            var combo = new ComboBox { MinWidth = 190, ItemsSource = p.Options.Select(o => o.Label).ToList() };
            combo.SelectionChanged += (_, _) => { if (combo.SelectedIndex >= 0) Set(p, combo.SelectedIndex); };
            control = combo;
        }
        _controls.Add((p, control));
        var row = Row(p.Title, p.Description, control, $"{p.Keywords} {p.Help} {(p.Supported ? "" : "needs fleasion")} {string.Join(' ', p.Options.Select(o => o.Label))}");
        if (!p.Supported) MarkFleasion(row);
        if (p.Help is not null) row.Help(p.Help);
    }

    /// <summary>A small tag after the title.</summary>
    private static void MarkFleasion(SettingRow row)
    {
        var tag = new Border { Child = Ui.Muted("Needs Fleasion", 11), Padding = new Thickness(7, 1, 7, 2), Margin = new Thickness(8, 0, 0, 0), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center, ToolTip = "Only works while Fleasion is on, because this flag is not on Roblox's own list." };
        tag.SetResourceReference(Border.BorderBrushProperty, "ControlStrokeColorDefaultBrush");
        tag.SetResourceReference(Border.BackgroundProperty, "ControlFillColorDefaultBrush");
        ((Panel)((Panel)((Panel)row.Child).Children[0]).Children[0]).Children.Add(tag); // row > texts > title line
    }

    /// <summary>Slider over the options with the chosen one next to it.</summary>
    private Panel Steps(EnginePreset p)
    {
        var slider = new Slider { Width = 200, Maximum = p.Options.Length - 1, TickFrequency = 1, IsSnapToTickEnabled = true, SmallChange = 1, LargeChange = 3, VerticalAlignment = VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(slider, p.Title);
        var text = Ui.Muted("");
        text.Width = 100;
        text.TextAlignment = TextAlignment.Right;
        text.VerticalAlignment = VerticalAlignment.Center;
        // one drag is one step for Undo
        var moving = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        moving.Tick += (_, _) => moving.Stop();
        slider.ValueChanged += (_, _) =>
        {
            if (_refreshing) return;
            Set(p, (int)slider.Value, remember: !moving.IsEnabled);
            text.Text = p.Options[(int)slider.Value].Label;
            moving.Stop();
            moving.Start();
        };
        return Ui.Across(slider, text);
    }

    private void Set(EnginePreset p, int option, bool remember = true)
    {
        if (_refreshing) return;
        if (option > 0 && !p.Supported && !Fleasion.IsOn(Settings) && !FleasionWarning.TurnOn(Settings, Window.GetWindow(this))) { OnShown(); return; }
        if (remember) Editor.Remember();
        p.Set(Settings.FastFlags, option);
    }

    public override void OnShown()
    {
        _refreshing = true;
        foreach (var (p, c) in _controls)
        {
            var i = p.Current(Settings.FastFlags);
            if (c is CheckBox box) box.IsChecked = i == 1;
            else if (c is ComboBox combo) combo.SelectedIndex = i; // -1 shows empty: set by hand to another value
            else if (c is Panel { Children: [Slider slider, TextBlock text] })
            {
                slider.Value = Math.Max(0, i);
                text.Text = i < 0 ? "Set by hand" : p.Options[i].Label;
            }
        }
        _refreshing = false;
    }
}

public class GraphicsPage : PresetPage
{
    public override string Title => "Fast Flags";
    public override string Group => "Main";
    public override string Glyph => "\uE7C1";

    public GraphicsPage(Settings settings, FlagEditor editor) : base(settings, editor, "Change how Roblox looks and how fast it runs. Roblox Studio is never changed.")
    {
        // same headings and order as Bloxstrap 2.9.1
        Toggle("Allow Blimpstrap to manage Fast Flags", "Turn this off to start Roblox without any of them. Your choices stay here.",
            () => Settings.ManageFastFlags, v => Settings.ManageFastFlags = v, "enable disable all fflag");
        Add(Ui.Text("Presets", 20, FontWeights.SemiBold));
        Section("Rendering and Graphics");
        AddPresets("Graphics");
        Link("Framerate limit", "It is one of Roblox's own settings now.", "Roblox settings", "fps unlocker cap frame rate");
        Row("Set up for an older PC", "Lowest quality, and no anti-aliasing, grass or terrain textures.", Ui.Button("Use", () =>
        {
            Editor.Remember();
            foreach (var (id, option) in EnginePresets.OlderPc) EnginePresets.All.First(p => p.Id == id).Set(Settings.FastFlags, option);
            OnShown();
        }), "low end laptop performance fps preset quick setup").Help("Changes four of the settings above. Terrain textures only go away while Fleasion is on. The rest works without it.");
        Section("User Interface and Layout");
        AddPresets("Screen");
        Add(new Border { Height = 16 });
        Row("Reset everything to defaults", "Removes every Fast Flag, also the ones you added yourself.", Ui.Button("Reset", () => { Editor.ResetAll(); OnShown(); }), "clear remove all");
        Link("Fast Flag Editor", "Manage your own Fast Flags. Use with caution.", "Fast Flag Editor", "fastflag json import export profiles fflag");
    }
}

public class FlagsPage : SettingsPage
{
    public override string Title => "Fast Flag Editor";
    public override string Group => "Main";
    public override string? ParentPage => "Fast Flags";
    public override string Glyph => "\uE7C1";

    private readonly FlagEditor _editor;

    public FlagsPage(Settings settings, FlagEditor editor) : base(settings, "Manage your own Fast Flags. Double-click a name or value to edit it.")
    {
        _editor = Add(editor);
        var scroll = (ScrollViewer)Content;
        var body = (StackPanel)scroll.Content;
        body.Children.RemoveAt(0); // the usual Back button: this page has it in the toolbar, like Bloxstrap
        void Fit()
        {
            var above = LayoutInformation.GetLayoutSlot(editor).Top;
            editor.Height = Math.Max(240, scroll.ActualHeight - above - body.Margin.Top - body.Margin.Bottom);
        }
        scroll.SizeChanged += (_, _) => Fit();
        body.SizeChanged += (_, _) => Fit();
    }

    public override void OnShown() => _editor.Reload();
    public override void CommitEdits() => _editor.Commit();
}
