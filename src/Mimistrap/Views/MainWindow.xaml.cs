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
    private string _savedJson;

    public MainWindow(Settings settings, string? page = null)
    {
        _settings = settings;
        _savedJson = settings.ToJson();
        InitializeComponent();
        VersionText.Text = "v" + typeof(App).Assembly.GetName().Version!.ToString(3);

        _pages = new()
        {
            new LaunchPage(settings), new AppearancePage(settings), new EnginePage(settings),
            new ModsPage(settings), new IntegrationsPage(settings), new GeneralPage(settings),
        };
        foreach (var p in _pages) Nav.Items.Add(NavItem(p));
        Nav.SelectedIndex = Math.Max(0, _pages.FindIndex(p => p.Title.Equals(page, StringComparison.OrdinalIgnoreCase)));

        Closing += OnClosing;
        Closed += (_, _) => Application.Current.Shutdown();
        PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            if (e.Key == Key.F) { SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; }
            if (e.Key == Key.S) { Save(); e.Handled = true; }
        };
    }

    public IEnumerable<string> PageNames => _pages.Select(p => p.Title);
    public FrameworkElement? CurrentBody => ((PageHost.Content as SettingsPage)?.Content as ScrollViewer)?.Content as FrameworkElement;
    public void GoToPage(string title) => Nav.SelectedIndex = _pages.FindIndex(p => p.Title == title);

    private static ListBoxItem NavItem(SettingsPage page)
    {
        var icon = new TextBlock { Text = page.Glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 15, Width = 28, VerticalAlignment = VerticalAlignment.Center };
        var item = new ListBoxItem { Content = Ui.Across(icon, new TextBlock { Text = page.Title, FontSize = 14 }), Padding = new Thickness(10, 8, 10, 8) };
        System.Windows.Automation.AutomationProperties.SetName(item, page.Title);
        return item;
    }

    private void Nav_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (Nav.SelectedIndex < 0) return;
        if (SearchBox.Text.Length > 0) SearchBox.Text = "";
        Show(_pages[Nav.SelectedIndex]);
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
        if (words.Length == 0) { if (Nav.SelectedIndex >= 0) Show(_pages[Nav.SelectedIndex]); return; }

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

    private void GoTo(SettingRow row)
    {
        SearchBox.Text = "";
        Nav.SelectedIndex = _pages.IndexOf(row.Page);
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
        switch (MessageBox.Show(this, "Save your changes before closing?", "Mimistrap", MessageBoxButton.YesNoCancel, MessageBoxImage.Question))
        {
            case MessageBoxResult.Yes: e.Cancel = !Save(); break;
            case MessageBoxResult.Cancel: e.Cancel = true; break;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e) => Save();
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Launch_Click(object sender, RoutedEventArgs e)
    {
        if (Save()) Process.Start(new ProcessStartInfo(Paths.Executable, "-player") { UseShellExecute = false });
    }
}
