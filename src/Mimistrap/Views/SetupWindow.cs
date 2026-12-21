using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Mimistrap.Core;
using Mimistrap.Loaders;
using Mimistrap.Views.Pages;

namespace Mimistrap.Views;

/// <summary>First run: the opening scene, a short welcome in the same sky, and a few choices. Every step can be skipped, and nothing is installed or created before the last button.</summary>
public class SetupWindow : Window
{
    /// <summary>How much of the sky's shade is on, so white text stays readable.</summary>
    public const double SceneShade = 0.6;

    private readonly Settings _target;
    private readonly Settings _settings; // a draft: closing halfway changes nothing
    private readonly ContentControl _host = new() { Focusable = false };
    private readonly TextBlock _step = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Foreground = new SolidColorBrush(Color.FromArgb(190, 255, 255, 255)) };
    private readonly Button _back, _next, _skip;
    private readonly Func<FrameworkElement>[] _pages;
    private readonly Sky _sky;
    private readonly FrameworkElement _bar;
    private readonly UIElement _shade;
    private readonly ScaleTransform _size = new(1, 1);
    private readonly TranslateTransform _place = new(), _hostPlace = new();
    private TextBlock? _name, _line; // on the first page
    private bool _busy;
    private int _index;
    private bool _install = true, _robloxShortcut, _appShortcut, _startMenu; // only created at the last step

    /// <summary>Asked after the opening scene and before the first page. No = the setup closes.</summary>
    public Func<bool>? AskFirst { get; init; }

    public SetupWindow(Settings settings)
    {
        _target = settings;
        _settings = settings.Clone();
        _robloxShortcut = _appShortcut = _startMenu = !settings.SetupDone; // running setup again shouldn't bring back deleted shortcuts
        Closed += (_, _) => { if (!Finished) Ui.ApplyTheme(_target.Theme); };
        Title = "Welcome to Blimpstrap";
        Icon = IconLibrary.Load("mimistrap");
        Width = 960; Height = 660;
        Background = Brushes.Black;
        ResizeMode = ResizeMode.CanMinimize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ThemeMode = ThemeMode.Dark; global::Mimistrap.Views.Look.Pink(Resources); // the backdrop is dark, so the controls must be too

        _pages = new Func<FrameworkElement>[] { Welcome, PickLook, Place, Play, Extras, Ready };
        _skip = Ui.Button("Skip setup", () => { _install = _robloxShortcut = _appShortcut = false; _ = Finish(); });
        _back = Ui.Button("Back", () => Go(_index - 1));
        _next = Ui.Button("Next", () => { if (_index == _pages.Length - 1) _ = Finish(); else Go(_index + 1); }, accent: true);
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
        _bar = bar;
        _host.RenderTransform = _hostPlace;

        _sky = new Sky(Width, Height, settings.SkyPalette, 260, always: true) { Power = 0.4 };
        _sky.Blimp.RenderTransformOrigin = new Point(0.5, 0.5);
        _sky.Blimp.RenderTransform = new TransformGroup { Children = { _size, _place } };
        _shade = _sky.Shade(-1, 0);
        Content = new Grid { Children = { _sky, layout } };
        Closing += (_, e) => e.Cancel = _busy; // not halfway through installing
        Go(0, 0);
        if (Look.Moves) Intro();
        else if (AskFirst is not null) ContentRendered += (_, _) => Ask();
    }

    /// <summary>Like a console starting up: black, the sky, the blimp, the name, a calm moment. Then it all moves up into the first page.</summary>
    private void Intro()
    {
        var black = new Border { Background = Brushes.Black };
        ((Grid)Content).Children.Add(black);
        _bar.IsHitTestVisible = false;
        _bar.Opacity = _line!.Opacity = _name!.Opacity = 0;
        _shade.Opacity = SceneShade;
        _hostPlace.Y = 62;
        (_place.X, _place.Y, _size.ScaleX, _size.ScaleY) = (-760, 70, 1.15, 1.15);

        var skipped = new TaskCompletionSource();
        void Skip(object sender, RoutedEventArgs e) { e.Handled = true; skipped.TrySetResult(); }
        PreviewMouseDown += Skip;
        PreviewKeyDown += Skip;
        ContentRendered += async (_, _) => // only now is anything visible
        {
            Fade(black, 0, 1500);
            Fly(0, -48, 1.15, 2300, 500);
            Fade(_name, 1, 700, 2300);
            await Task.WhenAny(skipped.Task, Task.Delay(4300));
            bool fast = skipped.Task.IsCompleted;
            PreviewMouseDown -= Skip;
            PreviewKeyDown -= Skip;
            ((Grid)Content).Children.Remove(black);
            if (!IsLoaded || !Ask()) return;
            int ms = fast ? 350 : 1000;
            Fade(_name, 1, 200);
            FlyFor(0, ms);
            Move(_hostPlace, TranslateTransform.YProperty, 0, ms);
            Fade(_line, 0.9, 500, ms - 300);
            Fade(_bar, 1, 500, ms - 300);
            _bar.IsHitTestVisible = true;
        };
    }

    private bool Ask()
    {
        if (AskFirst?.Invoke() == false) { Close(); return false; }
        _settings.TermsAccepted = _target.TermsAccepted; // the draft was made before the question
        return true;
    }

    private static void Move(Animatable what, DependencyProperty property, double to, int ms, int delay = 0)
    {
        if (!Look.Moves || ms == 0) { what.BeginAnimation(property, null); what.SetValue(property, to); return; }
        what.BeginAnimation(property, new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { BeginTime = TimeSpan.FromMilliseconds(delay), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } });
    }

    private static void Fade(UIElement what, double to, int ms, int delay = 0)
    {
        if (!Look.Moves || ms == 0) { what.BeginAnimation(OpacityProperty, null); what.Opacity = to; return; }
        what.BeginAnimation(OpacityProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { BeginTime = TimeSpan.FromMilliseconds(delay) });
    }

    /// <summary>Flies the blimp to a place, measured from the middle of the window.</summary>
    private void Fly(double x, double y, double size, int ms, int delay = 0)
    {
        Move(_place, TranslateTransform.XProperty, x, ms, delay);
        Move(_place, TranslateTransform.YProperty, y, ms, delay);
        Move(_size, ScaleTransform.ScaleXProperty, size, ms, delay);
        Move(_size, ScaleTransform.ScaleYProperty, size, ms, delay);
    }

    /// <summary>The blimp is there on the first and last page and out of the way on the pages with choices.</summary>
    private void FlyFor(int page, int ms)
    {
        bool front = page == 0 || page == _pages.Length - 1;
        if (front && _place.X > 600 && Look.Moves) // it left on the right, so it comes back from the left
        {
            _place.BeginAnimation(TranslateTransform.XProperty, null);
            _place.X = -760;
        }
        if (front) Fly(0, -105, 0.95, ms); else Fly(760, -260, 0.6, ms);
        Fade(_shade, 1, ms);
    }

    public int PageCount => _pages.Length;

    public void Go(int index, int flight = 900)
    {
        _index = Math.Clamp(index, 0, _pages.Length - 1);
        Show(_pages[_index]());
        FlyFor(_index, flight);
        _back.Visibility = _index == 0 ? Visibility.Hidden : Visibility.Visible;
        _skip.Visibility = _index == _pages.Length - 1 ? Visibility.Hidden : Visibility.Visible;
        _next.Content = _index == 0 ? "Get started" : _index < _pages.Length - 1 ? "Next" : _install ? "Install" : "Open settings";
        _step.Text = _index > 0 && _index < _pages.Length - 1 ? $"Step {_index} of {_pages.Length - 2}" : "";
    }

    private void Show(FrameworkElement page)
    {
        _host.Content = page;
        if (Look.Moves) page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
    }

    public bool Finished { get; private set; }

    private async Task Finish()
    {
        if (_busy) return;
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
        {
            _busy = true;
            try { await Installing(() => Installation.Install()); }
            catch (Exception ex) { Logger.Write(ex, "Setup could not install"); Ui.Warn($"Blimpstrap could not be installed. You can try again under Settings.\n\n{ex.Message}"); }
            _busy = false;
        }
        CreateShortcuts();
        Finished = true;
        Close();
    }

    /// <summary>The last page while the work runs: the blimp above a bar, like the launch window. At the end it flies off.</summary>
    public async Task Installing(Action work)
    {
        var rail = new LoaderRail { Width = 520, Height = 8, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 22, 0, 0) };
        rail.SetLayers(new Border { Background = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), CornerRadius = new CornerRadius(4) }, new Border { Background = Brushes.White, CornerRadius = new CornerRadius(4) });
        var page = Front("Installing Blimpstrap...", "This only takes a moment.", 28);
        page.Children.Add(rail);
        Show(page);
        _bar.Visibility = Visibility.Hidden;
        Fly(0, -105, 0.95, 300);
        var pilot = new SkyPilot(_sky, rail, 520);
        var least = Task.Delay(Look.Moves ? 2600 : 0); // copying is often over before anyone can read this
        await Task.Run(work);
        await least;
        _name!.Text = "Done";
        _line!.Text = "Opening the settings...";
        pilot.SetProgress(1);
        if (Look.Moves) await Task.Delay(1400);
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
        if (failed.Count > 0) Ui.Warn("Not every shortcut could be created:\n\n" + string.Join("\n", failed.Distinct()) + "\n\nYou can make them later under Shortcuts.");
    }

    private static TextBlock White(string text, double size, FontWeight weight) => new()
    { Text = text, FontSize = size, FontWeight = weight, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap };

    private FrameworkElement Welcome() => Front("Blimpstrap", "Roblox, set up your way.", 46);

    /// <summary>Two lines below the blimp.</summary>
    private StackPanel Front(string title, string text, double size)
    {
        _name = White(title, size, FontWeights.Bold);
        _line = White(text, 16, FontWeights.Normal);
        _name.TextAlignment = _line.TextAlignment = TextAlignment.Center;
        _line.Opacity = 0.9;
        _line.MaxWidth = 560;
        _line.Margin = new Thickness(0, 6, 0, 0);
        return new StackPanel { Margin = new Thickness(0, 312, 0, 0), Children = { _name, _line } };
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

    private FrameworkElement PickLook()
    {
        var p = Page("Pick a look", "This is what you see while Roblox starts. You can change it later under Appearance.");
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
        p.Children.Add(Line("Show my game on Discord", "Needs a Discord application ID, which you can add under Integrations.",
            Pick(new[] { ("Off", "Nothing"), ("Roblox", "Roblox"), ("Mimistrap", "Roblox with a Blimpstrap badge") }, _settings.DiscordMode, v => _settings.DiscordMode = v)));
        p.Children.Add(Line("Remember recent games", "Kept on this PC for five days.", Switch(_settings.KeepHistory, v => _settings.KeepHistory = v)));
        p.Children.Add(Line("Close Roblox when I leave a game", "", Switch(_settings.ExitOnLeave, v => _settings.ExitOnLeave = v)));
        return p;
    }

    private FrameworkElement Extras()
    {
        var p = Page("Extras", "Mods, old cursors and sounds, and ReShade have their own pages in the settings.");
        p.Children.Add(Line("Allow several Roblox windows", "For a second account or game.", Switch(_settings.MultiInstance, v => _settings.MultiInstance = v)));
        p.Children.Add(Line("Use Fleasion when it works", "Swaps skins and textures, and passes on blocked FastFlags. Downloads about 75 MB once.",
            Switch(_settings.FleasionMode != "Off", v => _settings.FleasionMode = v ? "Auto" : "Off")));
        return p;
    }

    private FrameworkElement Ready() => Front("You're ready", "Your current launcher still opens Roblox from the website. Under Bootstrapper you can make Blimpstrap the default. More shortcuts are under Shortcuts.", 32);
}
