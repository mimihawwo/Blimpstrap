using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Mimistrap.Core;
using Mimistrap.Loaders;
using Mimistrap.Views.Pages;

namespace Mimistrap.Views;

/// <summary>First run: a short welcome and a few choices. Every step can be skipped, and nothing is installed or created before the last button.</summary>
public class SetupWindow : Window
{
    private readonly Settings _target;
    private readonly Settings _settings; // a draft: closing halfway changes nothing
    private readonly ContentControl _host = new() { Focusable = false };
    private readonly TextBlock _step = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Foreground = new SolidColorBrush(Color.FromArgb(190, 255, 255, 255)) };
    private readonly Button _back, _next, _skip;
    private readonly Func<FrameworkElement>[] _pages;
    private int _index;
    private bool _install = true, _robloxShortcut, _appShortcut, _startMenu; // only created at the last step

    public SetupWindow(Settings settings)
    {
        _target = settings;
        _settings = settings.Clone();
        _robloxShortcut = _appShortcut = _startMenu = !settings.SetupDone; // running setup again shouldn't bring back deleted shortcuts
        Closed += (_, _) => { if (!Finished) Ui.ApplyTheme(_target.Theme); };
        Title = "Welcome to Blimpstrap";
        Icon = IconLibrary.Load("mimistrap");
        Width = 960; Height = 660;
        ResizeMode = ResizeMode.CanMinimize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ThemeMode = ThemeMode.Dark; // the backdrop is dark, so the controls must be too

        _pages = new Func<FrameworkElement>[] { Welcome, Look, Place, Play, Extras, Ready };
        _skip = Ui.Button("Skip setup", () => { _install = _robloxShortcut = _appShortcut = false; Finish(); });
        _back = Ui.Button("Back", () => Go(_index - 1));
        _next = Ui.Button("Next", () => { if (_index == _pages.Length - 1) Finish(); else Go(_index + 1); }, accent: true);
        _next.IsDefault = true;

        var bar = new DockPanel { Margin = new Thickness(24, 0, 24, 18), LastChildFill = false };
        var right = Ui.Across(_back, _next);
        DockPanel.SetDock(right, Dock.Right);
        bar.Children.Add(right);
        bar.Children.Add(_skip);
        _step.Margin = new Thickness(16, 0, 0, 0);
        bar.Children.Add(_step);

        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition());
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.Children.Add(_host);
        Grid.SetRow(bar, 1);
        layout.Children.Add(bar);
        Content = new Grid { Children = { new Waves(), layout } };
        Go(0);
    }

    public int PageCount => _pages.Length;

    public void Go(int index)
    {
        _index = Math.Clamp(index, 0, _pages.Length - 1);
        var page = _pages[_index]();
        _host.Content = page;
        _back.Visibility = _index == 0 ? Visibility.Hidden : Visibility.Visible;
        _skip.Visibility = _index == _pages.Length - 1 ? Visibility.Hidden : Visibility.Visible;
        _next.Content = _index == 0 ? "Get started" : _index == _pages.Length - 1 ? "Open settings" : "Next";
        _step.Text = _index > 0 && _index < _pages.Length - 1 ? $"Step {_index} of {_pages.Length - 2}" : "";
        if (SystemParameters.ClientAreaAnimation)
            page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(_index == 0 ? 700 : 180)));
    }

    public bool Finished { get; private set; }

    private void Finish()
    {
        _settings.SetupDone = true;
        try { _settings.Save(); }
        catch (Exception ex)
        {
            Logger.Write(ex, "Setup could not save");
            Ui.Warn($"Your choices could not be saved:\n\n{ex.Message}");
            return;
        }
        (_target.Theme, _target.LoaderStyle, _target.LoaderIcon, _target.LoaderIconPath) = (_settings.Theme, _settings.LoaderStyle, _settings.LoaderIcon, _settings.LoaderIconPath);
        (_target.MultiInstance, _target.FleasionMode) = (_settings.MultiInstance, _settings.FleasionMode);
        (_target.DiscordMode, _target.KeepHistory, _target.ExitOnLeave, _target.SetupDone) = (_settings.DiscordMode, _settings.KeepHistory, _settings.ExitOnLeave, true);
        _target.RobloxRoot = _settings.RobloxRoot;
        if (_install)
            try { Installation.Install(); }
            catch (Exception ex) { Logger.Write(ex, "Setup could not install"); Ui.Warn($"Blimpstrap could not be installed. You can try again under Settings.\n\n{ex.Message}"); }
        CreateShortcuts();
        Finished = true;
        Close();
    }

    private void CreateShortcuts()
    {
        var failed = new List<string>();
        foreach (var folder in _startMenu ? new[] { Shortcuts.Desktop, Shortcuts.StartMenu } : new[] { Shortcuts.Desktop })
            foreach (var (wanted, name, arguments, icon) in new[] { (_robloxShortcut, "Roblox", "-player", _settings.LoaderIcon), (_appShortcut, "Blimpstrap", "", "mimistrap") })
            {
                if (!wanted) continue;
                try { Shortcuts.Create(folder, name, arguments, IconLibrary.IcoFile(icon, _settings.LoaderIconPath)); }
                catch (Exception ex) { Logger.Write(ex, "Setup could not create a shortcut"); failed.Add(ex.Message); }
            }
        if (failed.Count > 0) Ui.Warn("Not every shortcut could be created:\n\n" + string.Join("\n", failed.Distinct()) + "\n\nYou can make them later under Launch.");
    }

    private static TextBlock White(string text, double size, FontWeight weight) => new()
    { Text = text, FontSize = size, FontWeight = weight, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap };

    private FrameworkElement Welcome()
    {
        var logo = new Image { Source = IconLibrary.Load("mimistrap"), Width = 92, Height = 92, Margin = new Thickness(0, 0, 0, 22) };
        var title = White("Blimpstrap", 40, FontWeights.SemiBold);
        var text = White("Roblox, set up your way.", 16, FontWeights.Normal);
        title.HorizontalAlignment = text.HorizontalAlignment = HorizontalAlignment.Center;
        text.Opacity = 0.85;
        return new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { logo, title, text } };
    }

    private static StackPanel Page(string title, string text)
    {
        var p = new StackPanel { Margin = new Thickness(60, 40, 60, 0), MaxWidth = 720 };
        p.Children.Add(White(title, 26, FontWeights.SemiBold));
        var t = White(text, 13, FontWeights.Normal);
        t.Opacity = 0.85;
        t.Margin = new Thickness(0, 4, 0, 18);
        p.Children.Add(t);
        return p;
    }

    private static Border Line(string title, string help, FrameworkElement control)
    {
        System.Windows.Automation.AutomationProperties.SetName(control, title);
        control.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(control, Dock.Right);
        var text = new StackPanel { Children = { White(title, 14, FontWeights.Normal) }, Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };
        if (help.Length > 0) { var h = White(help, 12, FontWeights.Normal); h.Opacity = 0.75; text.Children.Add(h); }
        return new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(120, 10, 12, 24)), CornerRadius = new CornerRadius(6), Padding = new Thickness(16, 11, 16, 11), Margin = new Thickness(0, 0, 0, 8),
            Child = new DockPanel { Children = { control, text } },
        };
    }

    private static CheckBox Switch(bool on, Action<bool> set)
    {
        var b = new CheckBox { Style = (Style)Application.Current.Resources["Switch"], IsChecked = on };
        b.Checked += (_, _) => set(true);
        b.Unchecked += (_, _) => set(false);
        return b;
    }

    private static ComboBox Pick(IReadOnlyList<(string Value, string Label)> options, string current, Action<string> set)
    {
        var c = new ComboBox { MinWidth = 210, ItemsSource = options.Select(o => o.Label).ToList(), SelectedIndex = Math.Max(0, options.ToList().FindIndex(o => o.Value == current)) };
        c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0) set(options[c.SelectedIndex].Value); };
        return c;
    }

    private FrameworkElement Look()
    {
        var p = Page("Pick a look", "This is what you see while Roblox starts. You can change it later under Launch window.");
        var show = new ContentControl { Focusable = false, HorizontalAlignment = HorizontalAlignment.Center, Height = 205, Margin = new Thickness(0, 6, 0, 0) };
        void Redraw() => show.Content = LoaderCatalog.Drawing(_settings, 480, 205);
        p.Children.Add(Line("Settings theme", "", Pick(new[] { ("System", "Same as Windows"), ("Light", "Light"), ("Dark", "Dark") }, _settings.Theme, v => { _settings.Theme = v; Ui.ApplyTheme(v); })));
        p.Children.Add(Line("Launch window", "Shown while Roblox starts.", Pick(LoaderCatalog.All.Select(s => (s.Id, $"{s.Name} ({s.Era})")).ToList(), _settings.LoaderStyle, v => { _settings.LoaderStyle = v; Redraw(); })));
        p.Children.Add(Line("Launch window icon", "", IconPicker.Create(_settings.LoaderIcon, _settings.LoaderIconPath, out _, (id, path) => { _settings.LoaderIcon = id; _settings.LoaderIconPath = path; Redraw(); })));
        Redraw();
        p.Children.Add(show);
        var try_ = Ui.Button("Preview full size", () => LoaderPreview.Show(_settings, this));
        try_.HorizontalAlignment = HorizontalAlignment.Center;
        try_.Margin = new Thickness(0, 10, 0, 0);
        p.Children.Add(try_);
        return p;
    }

    private FrameworkElement Place()
    {
        var p = Page("Install and shortcuts", "Where everything goes, and how you open it.");
        var path = new TextBox { Width = 330, IsReadOnly = true };
        void SetRoot(string? root) { _settings.RobloxRoot = root; path.Text = LaunchPage.VersionsIn(root); }
        SetRoot(_settings.RobloxRoot);
        p.Children.Add(Line("Install Blimpstrap", "Adds it to Windows' list of apps, where you can also uninstall it.", Switch(_install, v => _install = v)));
        p.Children.Add(Line("Roblox folder", "Roblox needs about 1 GB.", Ui.Across(path, Ui.Button("Browse", () => LaunchPage.Browse(SetRoot)), Ui.Button("Default", () => SetRoot(null)))));
        p.Children.Add(Line("Roblox shortcut", "On the desktop. Starts Roblox with the icon you picked.", Switch(_robloxShortcut, v => _robloxShortcut = v)));
        p.Children.Add(Line("Blimpstrap shortcut", "On the desktop. Opens these settings.", Switch(_appShortcut, v => _appShortcut = v)));
        p.Children.Add(Line("Also in the Start menu", "Adds the same shortcuts there.", Switch(_startMenu, v => _startMenu = v)));
        return p;
    }

    private FrameworkElement Play()
    {
        var p = Page("How you play", "Blimpstrap doesn't start with Windows and doesn't stay in the tray.");
        p.Children.Add(Line("Show my game on Discord", "Needs a Discord application ID, which you can add under Discord.",
            Pick(new[] { ("Off", "Nothing"), ("Roblox", "Roblox"), ("Mimistrap", "Roblox with a Blimpstrap badge") }, _settings.DiscordMode, v => _settings.DiscordMode = v)));
        p.Children.Add(Line("Remember recent games", "Kept on this PC for five days.", Switch(_settings.KeepHistory, v => _settings.KeepHistory = v)));
        p.Children.Add(Line("Close Roblox when I leave a game", "", Switch(_settings.ExitOnLeave, v => _settings.ExitOnLeave = v)));
        return p;
    }

    private FrameworkElement Extras()
    {
        var p = Page("Extras", "Mods, old cursors and sounds, and ReShade each have their own page in the settings.");
        p.Children.Add(Line("Allow several Roblox windows", "For a second account or game.", Switch(_settings.MultiInstance, v => _settings.MultiInstance = v)));
        p.Children.Add(Line("Use Fleasion when it works", "Swaps skins and textures, and passes on blocked FastFlags. Downloads about 75 MB once.",
            Switch(_settings.FleasionMode != "Off", v => _settings.FleasionMode = v ? "Auto" : "Off")));
        return p;
    }

    private FrameworkElement Ready()
    {
        var p = Page("You're ready", "Your current launcher still opens Roblox from the website. Under Launch you can make Blimpstrap the default. More shortcuts are under Shortcuts.");
        return p;
    }

    /// <summary>Night-blue backdrop with three slow waves near the bottom.</summary>
    private class Waves : Grid
    {
        public Waves()
        {
            ClipToBounds = true;
            Background = new LinearGradientBrush(new GradientStopCollection
            {
                new(Color.FromRgb(5, 7, 18), 0), new(Color.FromRgb(12, 22, 56), 0.62), new(Color.FromRgb(36, 74, 150), 1),
            }, new Point(0, 0), new Point(0, 1));
            // a Canvas doesn't clip its children, so the parts left of the window can slide in
            var canvas = new Canvas();
            for (int i = 0; i < 3; i++) canvas.Children.Add(Wave(i));
            Children.Add(canvas);
        }

        private static System.Windows.Shapes.Path Wave(int i)
        {
            const double period = 420;
            double y = 500 + i * 34, amp = 26 - i * 4;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(-period, y), true, true);
                for (double x = -period; x < 1400; x += period)
                    c.BezierTo(new Point(x + period * 0.33, y - amp * 2), new Point(x + period * 0.66, y + amp * 2), new Point(x + period, y), false, true);
                c.LineTo(new Point(1400, 900), false, false);
                c.LineTo(new Point(-period, 900), false, false);
            }
            var shift = new TranslateTransform(i * -90, 0);
            if (SystemParameters.ClientAreaAnimation)
                shift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-i * 90, -i * 90 + period, TimeSpan.FromSeconds(16 + i * 7)) { RepeatBehavior = RepeatBehavior.Forever });
            // the wave starts one or more periods to the left, so moving right by one period loops without a seam
            return new System.Windows.Shapes.Path { Data = g, Fill = new SolidColorBrush(Color.FromArgb((byte)(34 + i * 16), 120, 170, 255)), RenderTransform = shift };
        }
    }
}
