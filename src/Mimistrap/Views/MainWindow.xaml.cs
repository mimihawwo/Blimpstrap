using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Mimistrap.Core;
using Mimistrap.Views.Pages;

namespace Mimistrap.Views;

public partial class MainWindow : Window
{
    private readonly Settings _settings;
    private readonly List<SettingsPage> _pages;
    private readonly EditorPresence _discord = new();
    private string _savedJson;

    /// <param name="fromSetup">The setup hands over: its sky covers this window for a moment.</param>
    /// <param name="fromStart">The start window hands over in the same way.</param>
    /// <param name="updated">Just updated: starts on the changelog.</param>
    public MainWindow(Settings settings, string? page = null, bool fromSetup = false, bool fromStart = false, bool updated = false)
    {
        _settings = settings;
        _savedJson = settings.ToJson();
        InitializeComponent();
        VersionText.Text = "v" + typeof(App).Assembly.GetName().Version!.ToString(3);

        var flags = new FlagEditor(settings, () => { }); // shared, so Undo covers changes from every page
        _pages = new()
        {
            new IntegrationsPage(settings), new GamesPage(settings), new DiscordPage(settings),
            new LaunchPage(settings), new VersionsPage(settings),
            new ClassicPage(settings, flags), new ModsPage(settings),
            new GraphicsPage(settings, flags), new FlagsPage(settings, flags),
            new LoaderPage(settings), new ShortcutsPage(settings),
            new RobloxSettingsPage(settings, flags), new ShadersPage(settings), new FleasionPage(settings),
            new GeneralPage(settings), new AboutPage(settings), new ChangelogPage(settings),
        };
        foreach (var group in _pages.GroupBy(p => p.Group))
        {
            if (Nav.Items.Count > 0) Nav.Items.Add(NavLine());
            foreach (var p in group.Where(p => p.ParentPage is null)) Nav.Items.Add(NavItem(p));
        }
        Select(_pages.Find(p => p.Title.Equals(updated ? "Changelog" : page, StringComparison.OrdinalIgnoreCase)) ?? _pages[0]);

        if (updated) StatusText.Text = $"Blimpstrap was updated to {VersionText.Text[1..]}.";

        ShowPicture();
        Chrome.Attach(this);
        if (!Screenshots.Active && !fromSetup) RememberPlace();

        Logo.MouseEnter += (_, _) => Look.Pop(Logo);
        if ((fromSetup || fromStart && settings.OpeningScene) && Look.Moves) OpeningScene.Play(Root, this, settings.SkyPalette, arrive: false);
        else if (settings.OpeningScene && page is null && Look.Moves) OpeningScene.Play(Root, this, settings.SkyPalette);
        if (!Screenshots.Active)
        {
            void Tell() => _discord.Update(_settings, _current!.Title, _settings.DiscordWhileEditing ? LaunchController.RunningClients() : 0);
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(5) }; // Roblox can open and close meanwhile
            timer.Tick += (_, _) => Tell();
            timer.Start();
            Closed += (_, _) => { timer.Stop(); _discord.Dispose(); };
            Tell();
            SelfUpdate.CleanUp();
            if (settings.Updates != "Off") _ = LookForUpdateAsync();
            if (Installation.IsInstalled) ShowLinks(ProtocolHandler.Missing());
        }
        Closing += OnClosing;
        Closed += (_, _) => Application.Current.Shutdown();
        PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            if (e.Key == Key.F) { SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; }
            if (e.Key == Key.S) { Save(); e.Handled = true; }
        };
    }

    /// <summary>The picture behind the settings, under a veil of the theme's own colours so everything stays readable.</summary>
    public void ShowPicture()
    {
        var file = _settings.AppPicture is { } name ? Path.Combine(Paths.Base, name) : null;
        Picture.Visibility = Visibility.Collapsed;
        if (!File.Exists(file)) return;
        try
        {
            var image = new System.Windows.Media.Imaging.BitmapImage();
            image.BeginInit();
            image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; // or the file could not be replaced
            image.CreateOptions = System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreImageCache;
            image.DecodePixelWidth = 1920;
            image.UriSource = new Uri(file);
            image.EndInit();
            Picture.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
            Picture.Opacity = _settings.AppPictureStrength;
            Picture.Visibility = Visibility.Visible;
        }
        catch (Exception ex) { Logger.Write(ex, "The background picture can't be shown"); }
    }

    /// <summary>Opens where it was closed, also when it filled the screen.</summary>
    private void RememberPlace()
    {
        var state = State.Load();
        if (state.Window is { Length: 4 } w && w.All(double.IsFinite) && Fits(new Rect(w[0], w[1], Math.Max(MinWidth, w[2]), Math.Max(MinHeight, w[3])), Screens()) is { } place)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            (Left, Top, Width, Height) = (place.X, place.Y, place.Width, place.Height);
        }
        if (state.WindowFull) WindowState = WindowState.Maximized;
        Closing += (_, _) => // afterwards the window no longer knows where it was
        {
            try
            {
                var now = State.Load(); // a launch may have written to it meanwhile
                var r = RestoreBounds;
                if (!r.IsEmpty) now.Window = [r.X, r.Y, r.Width, r.Height];
                now.WindowFull = WindowState == WindowState.Maximized;
                now.Save();
            }
            catch (Exception ex) { Logger.Write(ex, "The window's place could not be saved"); }
        };
    }

    private static Rect Screens() => new(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);

    /// <summary>The place if its title bar can still be reached, or null, for example when that screen is gone.</summary>
    public static Rect? Fits(Rect window, Rect screens)
    {
        var grip = Rect.Intersect(new Rect(window.X, window.Y, window.Width, 40), screens);
        return !grip.IsEmpty && grip.Width >= 200 && grip.Height >= 30 ? window : null;
    }

    public IEnumerable<string> PageNames => _pages.Select(p => p.Title);
    public IEnumerable<SettingRow> RowsOf(string title) => _pages.First(p => p.Title == title).Rows;
    public FrameworkElement? CurrentBody => ((PageHost.Content as SettingsPage)?.Content as ScrollViewer)?.Content as FrameworkElement;
    public void GoToPage(string title) => Select(_pages.First(p => p.Title == title));

    private SettingsPage? _current;

    /// <summary>Selects the page in the sidebar, or the page it opens from.</summary>
    private void Select(SettingsPage page)
    {
        if (page == _current && PageHost.Content == page) return;
        _current = page;
        var inBar = page.ParentPage is { } parent ? _pages.First(p => p.Title == parent) : page;
        _selecting = true;
        Nav.SelectedItem = Nav.Items.OfType<ListBoxItem>().First(i => i.Tag == inBar);
        _selecting = false;
        if (SearchBox.Text.Length > 0) SearchBox.Text = "";
        Show(page);
        page.PlayEntrance();
    }

    private bool _selecting;

    private static ListBoxItem NavLine()
    {
        var line = new Border { Height = 1, Margin = new Thickness(0, 0, 0, 0) };
        line.SetResourceReference(Border.BackgroundProperty, "CardStrokeColorDefaultBrush");
        return new ListBoxItem { Content = line, HorizontalContentAlignment = HorizontalAlignment.Stretch, IsEnabled = false, Focusable = false, IsHitTestVisible = false, Padding = new Thickness(10, 9, 10, 9) };
    }

    private static ListBoxItem NavItem(SettingsPage page)
    {
        var icon = new TextBlock { Text = page.Glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 17, Width = 32, VerticalAlignment = VerticalAlignment.Center };
        var item = new ListBoxItem { Content = Ui.Across(icon, new TextBlock { Text = page.Title, FontSize = 14 }), Padding = new Thickness(13, 8, 10, 8), Tag = page };
        System.Windows.Automation.AutomationProperties.SetName(item, page.Title);
        return item;
    }

    private void Nav_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_selecting || (Nav.SelectedItem as ListBoxItem)?.Tag is not SettingsPage page) return;
        Select(page);
        if (((Nav.SelectedItem as ListBoxItem)?.Content as Panel)?.Children[0] is FrameworkElement icon) Look.Pop(icon);
    }

    private void Show(SettingsPage page)
    {
        PageHost.Content = page;
        page.OnShown();
    }

    private void Search_Changed(object sender, TextChangedEventArgs e)
    {
        SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var words = SearchBox.Text.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) { if (_current is { } page && PageHost.Content != page) Show(page); return; }

        var list = new StackPanel { Margin = new Thickness(28, 18, 28, 24), MaxWidth = 980 };
        var hits = _pages.SelectMany(p => p.Rows).Where(r => r.Matches(words)).ToList();
        list.Children.Add(Ui.Text(hits.Count == 0 ? "No settings match" : $"{hits.Count} result{(hits.Count == 1 ? "" : "s")}", 20, FontWeights.SemiBold));
        foreach (var hit in hits)
        {
            var text = new StackPanel();
            text.Children.Add(Ui.Text(hit.Title));
            text.Children.Add(Ui.Muted(hit.Section.Length > 0 ? $"{hit.Page.Title} › {hit.Section}" : hit.Page.Title));
            var b = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(14, 9, 14, 9), Margin = new Thickness(0, 8, 0, 0) };
            b.Click += (_, _) => GoTo(hit);
            list.Children.Add(b);
        }
        PageHost.Content = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    /// <summary>What a click on a search result does.</summary>
    internal void GoTo(SettingRow row)
    {
        SearchBox.Text = "";
        Select(row.Page);
        Dispatcher.BeginInvoke(() => row.Page.ScrollTo(row), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    public bool HasUnsavedChanges
    {
        get { foreach (var p in _pages) p.CommitEdits(); return _settings.ToJson() != _savedJson; }
    }

    private bool Save()
    {
        try
        {
            foreach (var p in _pages) p.CommitEdits();
            _settings.Save();
            _savedJson = _settings.ToJson();
            foreach (var old in Directory.GetFiles(Paths.Base, "Background.*"))
                if (Path.GetFileName(old) != _settings.AppPicture) File.Delete(old); // a former background picture
            if (Installation.IsInstalled && !Paths.Same(Paths.App, Paths.AppTarget)) Installation.Install(); // the folder was changed
            (PageHost.Content as SettingsPage)?.OnShown(); // the install folder may have changed
            StatusText.Text = $"Saved at {DateTime.Now:HH:mm:ss}. Changes apply the next time Roblox starts.";
            return true;
        }
        catch (Exception ex)
        {
            Logger.Write(ex, "Save failed");
            Ui.Warn($"Settings could not be saved:\n\n{ex.Message}");
            return false;
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!HasUnsavedChanges) return;
        switch (MessageBox.Show(this, "Save your changes before closing?", "Blimpstrap", MessageBoxButton.YesNoCancel, MessageBoxImage.Question))
        {
            case MessageBoxResult.Yes: e.Cancel = !Save(); break;
            case MessageBoxResult.Cancel: e.Cancel = true; break;
        }
    }

    /// <summary>Warns when the Play button on the website can't work, because the launcher it opens was deleted.</summary>
    public void ShowLinks(string? missing)
    {
        LinksButton.Visibility = missing is null ? Visibility.Collapsed : Visibility.Visible;
        if (missing is not null) StatusText.Text = ProtocolHandler.Explain(missing);
    }

    private void Links_Click(object sender, RoutedEventArgs e) => Ui.Try(() =>
    {
        ProtocolHandler.Register();
        ShowLinks(null);
        StatusText.Text = "Fixed. Blimpstrap opens Roblox links now.";
        (PageHost.Content as SettingsPage)?.OnShown();
    });

    private ToolRelease? _update;

    /// <summary>Shows the update button when there is a newer Blimpstrap. True when there is one.</summary>
    /// <param name="tell">The user asked, so a failure is reported.</param>
    public async Task<bool> LookForUpdateAsync(bool tell = false)
    {
        try { if (await Task.Run(() => SelfUpdate.CheckAsync()) is { } found) ShowUpdate(found); }
        catch (Exception ex)
        {
            Logger.Write(ex, "Could not look for a newer Blimpstrap");
            if (tell) throw;
        }
        return _update is not null;
    }

    public void ShowUpdate(ToolRelease release)
    {
        _update = release;
        UpdateButton.Content = $"Update to {release.Version.TrimStart('v')}";
        UpdateButton.Visibility = Visibility.Visible;
    }

    private async void Update_Click(object sender, RoutedEventArgs e)
    {
        if (_update is not { } release) return;
        UpdateButton.IsEnabled = false;
        try
        {
            await SelfUpdate.RunAsync(release, p => Dispatcher.BeginInvoke(() => { if (!UpdateButton.IsEnabled) StatusText.Text = $"Downloading the update... {p:P0}"; }));
            StatusText.Text = "The update is ready. It asks you in its own window.";
        }
        catch (Exception ex)
        {
            Logger.Write(ex, "The update could not be downloaded");
            StatusText.Text = "";
            Ui.Warn($"The update could not be downloaded:\n\n{ex.Message}");
        }
        UpdateButton.IsEnabled = true;
    }

    private void Save_Click(object sender, RoutedEventArgs e) => Save();
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Launch_Click(object sender, RoutedEventArgs e)
    {
        if (Save()) Process.Start(new ProcessStartInfo(Paths.Executable, "-player") { UseShellExecute = false });
    }
}
