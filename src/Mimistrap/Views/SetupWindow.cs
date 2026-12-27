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
    private bool _desktop, _startMenu, _robloxShortcut, _appShortcut; // only created at the last step

    /// <summary>Makes the settings window that takes over at the end. Without one the setup just closes.</summary>
    public Func<Window>? OpenSettings { get; init; }
    /// <summary>The user picked "Install and play".</summary>
    public bool Play { get; private set; }

    public SetupWindow(Settings settings)
    {
        _target = settings;
        _settings = settings.Clone();
        _desktop = _startMenu = _robloxShortcut = _appShortcut = !settings.SetupDone; // running setup again shouldn't bring back deleted shortcuts
        Closed += (_, _) => { if (!Finished) Ui.ApplyTheme(_target.Theme); };
        Title = "Welcome to Blimpstrap";
        Icon = IconLibrary.Load("mimistrap");
        Width = 960; Height = 660;
        Background = Brushes.Black;
        ResizeMode = ResizeMode.CanMinimize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ThemeMode = ThemeMode.Dark; global::Mimistrap.Views.Look.Tint(Resources); // the backdrop is dark, so the controls must be too

        _pages = new Func<FrameworkElement>[] { Welcome, PickLook, Place, Playing, Extras, Ready };
        _skip = Ui.Button("Skip setup", () => { _robloxShortcut = _appShortcut = false; _ = Finish(install: false); });
        _back = Ui.Button("Back", () => Go(_index - 1));
        _next = Ui.Button("Next", () => Go(_index + 1), accent: true);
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
        Chrome.Attach(this, light: true);
        Go(0, 0);
        if (Look.Moves) Intro();
    }

    /// <summary>Like a console starting up: black, the sky, the blimp, the name, a calm moment. Then it all moves up into the first page.</summary>
    private void Intro()
    {
        var black = new Border { Background = Brushes.Black };
        var scene = (Grid)_sky.Parent;
        scene.Children.Add(black);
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
            scene.Children.Remove(black);
            if (!IsLoaded) return;
            int ms = fast ? 350 : 1000;
            Fade(_name, 1, 200);
            FlyFor(0, ms);
            Move(_hostPlace, TranslateTransform.YProperty, 0, ms);
            Fade(_line, 0.9, 500, ms - 300);
            Fade(_bar, 1, 500, ms - 300);
            _bar.IsHitTestVisible = true;
        };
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
        _next.Visibility = _index == _pages.Length - 1 ? Visibility.Collapsed : Visibility.Visible; // the last page has two buttons of its own
        _next.Content = _index == 0 ? "Get started" : "Next";
        _step.Text = _index > 0 && _index < _pages.Length - 1 ? $"Step {_index} of {_pages.Length - 2}" : "";
    }

    private void Show(FrameworkElement page)
    {
        _host.Content = page;
        if (Look.Moves) page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
    }

    public bool Finished { get; private set; }

    /// <param name="play">Start Roblox afterwards instead of opening the settings.</param>
    private async Task Finish(bool install = true, bool play = false)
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
        (_target.MultiInstance, _target.FleasionMode, _target.FleasionAccepted) = (_settings.MultiInstance, _settings.FleasionMode, _settings.FleasionAccepted);
        (_target.DiscordMode, _target.KeepHistory, _target.ExitOnLeave, _target.SetupDone) = (_settings.DiscordMode, _settings.KeepHistory, _settings.ExitOnLeave, true);
        _target.RobloxRoot = _settings.RobloxRoot;
        if (install)
        {
            _busy = true;
            try { await Installing(() => Installation.Install(), play ? "Starting Roblox..." : "Opening the settings..."); }
            catch (Exception ex) { Logger.Write(ex, "Setup could not install"); Ui.Warn($"Blimpstrap could not be installed. You can try again under Settings.\n\n{ex.Message}"); }
            _busy = false;
        }
        CreateShortcuts();
        (Finished, Play) = (true, play);
        if (play || OpenSettings is null) { Close(); return; }
        var next = Ui.InFront(OpenSettings());
        next.WindowStartupLocation = WindowStartupLocation.Manual;
        (next.Left, next.Top) = (Left + (Width - next.Width) / 2, Top + (Height - next.Height) / 2);
        next.ContentRendered += (_, _) => Close(); // only when the other one is there, so nothing flashes in between
        next.Show();
    }

    /// <summary>The last page while the work runs: the blimp above a bar, like the launch window. At the end it flies off.</summary>
    public async Task Installing(Action work, string then)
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
        _line!.Text = then;
        pilot.SetProgress(1);
        if (Look.Moves) await Task.Delay(1400);
    }

    private void CreateShortcuts()
    {
        var failed = new List<string>();
        foreach (var folder in new[] { (_desktop, Shortcuts.Desktop), (_startMenu, Shortcuts.StartMenu) }.Where(f => f.Item1).Select(f => f.Item2))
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
        return Card(new DockPanel { Children = { control, text } });
    }

    private static Border Card(UIElement inside) => new()
    { Background = new SolidColorBrush(Color.FromArgb(120, 10, 12, 24)), CornerRadius = new CornerRadius(6), Padding = new Thickness(16, 11, 16, 11), Margin = new Thickness(0, 0, 0, 8), Child = inside };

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
        FrameworkElement icon = null!;
        void Redraw()
        {
            show.Content = LoaderCatalog.Drawing(_settings, 480, 205);
            icon.Visibility = LoaderCatalog.Get(_settings.LoaderStyle).Shows(LoaderParts.Sky) ? Visibility.Collapsed : Visibility.Visible;
        }
        p.Children.Add(Line("Settings theme", "", Pick(new[] { ("System", "Same as Windows"), ("Light", "Light"), ("Dark", "Dark") }, _settings.Theme, v => { _settings.Theme = v; Ui.ApplyTheme(v); })));
        p.Children.Add(Line("Launch window", "Shown while Roblox starts.", Pick(LoaderCatalog.All.Select(s => (s.Id, $"{s.Name} ({s.Era})")).ToList(), _settings.LoaderStyle, v => { _settings.LoaderStyle = v; Redraw(); })));
        icon = Line("Launch window icon", "", IconPicker.Create(_settings.LoaderIcon, _settings.LoaderIconPath, out _, (id, path) => { _settings.LoaderIcon = id; _settings.LoaderIconPath = path; Redraw(); }));
        p.Children.Add(icon);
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
        var p = Page("Choose where to install", "Blimpstrap and Roblox both go into this folder. Roblox needs about 1 GB.");
        var path = new TextBox { IsReadOnly = true, VerticalContentAlignment = VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(path, "Folder");
        void SetRoot(string? root) { _settings.RobloxRoot = root; path.Text = Paths.HomeIn(root); }
        SetRoot(_settings.RobloxRoot);
        var buttons = Ui.Across(Ui.Button("Browse", () => LaunchPage.Browse(SetRoot)), Ui.Button("Reset", () => SetRoot(null)));
        buttons.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(buttons, Dock.Right);
        p.Children.Add(Card(new DockPanel { Children = { buttons, path } }));

        Head("Shortcuts", "Where do you want them?");
        Pair(Line("Desktop", "", Switch(_desktop, v => _desktop = v)), Line("Start menu", "", Switch(_startMenu, v => _startMenu = v)));
        Head("", "What should they open?");
        Pair(Line("Launch Roblox", "", Switch(_robloxShortcut, v => _robloxShortcut = v)), Line("Blimpstrap settings", "", Switch(_appShortcut, v => _appShortcut = v)));
        return p;

        void Head(string title, string text)
        {
            if (title.Length > 0) { var t = White(title, 20, FontWeights.SemiBold); t.Margin = new Thickness(0, 14, 0, 0); p.Children.Add(t); }
            var line = White(text, 13, FontWeights.Normal);
            line.Opacity = 0.85;
            line.Margin = new Thickness(0, 2, 0, 8);
            p.Children.Add(line);
        }
        void Pair(FrameworkElement a, FrameworkElement b)
        {
            (a.Margin, b.Margin) = (new Thickness(0, 0, 4, 8), new Thickness(4, 0, 0, 8));
            p.Children.Add(new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Children = { a, b } });
        }
    }

    private FrameworkElement Playing()
    {
        var p = Page("How you play", "Blimpstrap doesn't start with Windows and doesn't stay in the tray.");
        p.Children.Add(Line("Show my game on Discord", "",
            Pick(new[] { ("Off", "Nothing"), ("Roblox", "Roblox"), ("Mimistrap", "Roblox with a Blimpstrap badge") }, _settings.DiscordMode, v => _settings.DiscordMode = v)));
        p.Children.Add(Line("Remember recent games", "Kept on this PC for five days.", Switch(_settings.KeepHistory, v => _settings.KeepHistory = v)));
        p.Children.Add(Line("Close Roblox when I leave a game", "", Switch(_settings.ExitOnLeave, v => _settings.ExitOnLeave = v)));
        return p;
    }

    private FrameworkElement Extras()
    {
        var p = Page("Extras", "Mods, old cursors and sounds, and ReShade have their own pages in the settings.");
        p.Children.Add(Line("Allow several Roblox windows", "For a second account or game.", Switch(_settings.MultiInstance, v => _settings.MultiInstance = v)));
        CheckBox fleasion = null!;
        fleasion = Switch(Fleasion.IsOn(_settings), v =>
        {
            if (!v) _settings.FleasionMode = "Off";
            else if (!FleasionWarning.TurnOn(_settings, this)) fleasion.IsChecked = false;
        });
        p.Children.Add(Line("Use Fleasion", "Needed for old menus and blocked Fast Flags. It can get your account banned. Downloads 75 MB once.", fleasion));
        return p;
    }

    private FrameworkElement Ready()
    {
        var p = Front("You're ready", "Your current launcher still opens Roblox from the website. You can change that under Bootstrapper.", 32);
        Button Big(string glyph, string title, string text, bool play)
        {
            var icon = Ui.Glyph(glyph, 22);
            icon.Margin = new Thickness(0, 0, 14, 0);
            var words = new StackPanel { Children = { White(title, 16, FontWeights.SemiBold), White(text, 12.5, FontWeights.Normal) } };
            var row = new DockPanel { Children = { icon, words } };
            var b = new Button { Content = row, Width = 330, Padding = new Thickness(18, 13, 18, 14), Margin = new Thickness(6, 22, 6, 0), HorizontalContentAlignment = HorizontalAlignment.Stretch };
            System.Windows.Automation.AutomationProperties.SetName(b, title);
            if (play) b.SetResourceReference(StyleProperty, "AccentButtonStyle");
            b.Click += (_, _) => _ = Finish(play: play);
            return b;
        }
        p.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
            Children = { Big("\uE768", "Install and play", "Gets Roblox ready and starts it.", true), Big("\uE713", "Install and configure", "Opens the settings.", false) },
        });
        return p;
    }
}
