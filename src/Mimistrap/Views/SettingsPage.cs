using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Mimistrap.Views;

/// <summary>One settings page. Rows register themselves so the sidebar search can find them.</summary>
public abstract class SettingsPage : UserControl
{
    public abstract string Title { get; }
    /// <summary>Heading in the sidebar that this page is listed under.</summary>
    public abstract string Group { get; }
    /// <summary>Segoe Fluent Icons glyph.</summary>
    public abstract string Glyph { get; }

    protected Core.Settings Settings { get; }
    public List<SettingRow> Rows { get; } = new();
    private readonly StackPanel _body = new() { Margin = new Thickness(28, 18, 28, 24), MaxWidth = 980 };
    private readonly ScrollViewer _scroll;
    private string _section = "";

    protected SettingsPage(Core.Settings settings, string subtitle, bool header = true)
    {
        Settings = settings;
        _scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _body };
        Content = _scroll;
        if (!header) return;
        var badge = Look.Badge(Glyph, Group, 46);
        badge.Margin = new Thickness(0, 0, 16, 0);
        badge.VerticalAlignment = VerticalAlignment.Top;
        DockPanel.SetDock(badge, Dock.Left);
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Ui.Text(Title, 26, FontWeights.Bold) } };
        if (subtitle.Length > 0) words.Children.Add(Ui.Muted(subtitle));
        _body.Children.Add(new DockPanel { Margin = new Thickness(0, 4, 0, 10), Children = { badge, words } });
    }

    /// <summary>The first cards slide in one after another. The rest is below the fold and just appears.</summary>
    public void PlayEntrance()
    {
        for (int i = 0; i < _body.Children.Count && i < 14; i++) Look.Enter(_body.Children[i], 0, 14, i * 24);
    }

    /// <summary>Called each time the page is shown, for state that can change outside the app.</summary>
    public virtual void OnShown() { }

    /// <summary>Finishes an edit that is still open, before saving or checking for changes.</summary>
    public virtual void CommitEdits() { }

    protected void Section(string title, string? help = null)
    {
        _section = title;
        var t = Ui.Text(title, 16, FontWeights.SemiBold);
        t.Margin = new Thickness(0, 16, 0, help is null ? 8 : 2);
        _body.Children.Add(t);
        if (help is null) return;
        var h = Ui.Muted(help);
        h.Margin = new Thickness(0, 0, 0, 8);
        _body.Children.Add(h);
    }

    /// <summary>Card with title and description on the left and a control on the right.</summary>
    protected SettingRow Row(string title, string description, FrameworkElement? control = null, string keywords = "")
    {
        var row = new SettingRow(this, _section, title, description, control, keywords);
        Rows.Add(row);
        _body.Children.Add(row);
        return row;
    }

    protected SettingRow Toggle(string title, string description, Func<bool> get, Action<bool> set, string keywords = "")
    {
        var box = new CheckBox { Style = (Style)Application.Current.Resources["Switch"], IsChecked = get() };
        box.Checked += (_, _) => set(true);
        box.Unchecked += (_, _) => set(false);
        return Row(title, description, box, keywords);
    }

    /// <summary>Drop-down. Options are (value, label).</summary>
    protected SettingRow Choice(string title, string description, IEnumerable<(string Value, string Label)> options,
        Func<string> get, Action<string> set, string keywords = "")
    {
        var list = options.ToList();
        var combo = new ComboBox { MinWidth = 190, ItemsSource = list.Select(o => o.Label).ToList() };
        combo.SelectedIndex = Math.Max(0, list.FindIndex(o => o.Value == get()));
        combo.SelectionChanged += (_, _) => { if (combo.SelectedIndex >= 0) set(list[combo.SelectedIndex].Value); };
        return Row(title, description, combo, keywords + " " + string.Join(' ', list.Select(o => o.Label)));
    }

    protected SettingRow Input(string title, string description, Func<string> get, Action<string> set, double width = 260, string keywords = "")
    {
        var box = new TextBox { Width = width, Text = get() };
        box.TextChanged += (_, _) => set(box.Text.Trim());
        return Row(title, description, box, keywords);
    }

    /// <summary>Adds any element at the full width of the page.</summary>
    protected T Add<T>(T element) where T : UIElement { _body.Children.Add(element); return element; }

    public void ScrollTo(SettingRow row)
    {
        UpdateLayout();
        row.BringIntoView();
        row.Flash();
    }
}

public class SettingRow : Border
{
    public SettingsPage Page { get; }
    public string Section { get; }
    public string Title { get; }
    public FrameworkElement? Control { get; }
    private readonly string _search;
    private readonly TextBlock _description;

    public SettingRow(SettingsPage page, string section, string title, string description, FrameworkElement? control, string keywords)
    {
        Page = page; Section = section; Title = title; Control = control;
        _search = $"{page.Title} {section} {title} {description} {keywords}".ToLowerInvariant();
        SetResourceReference(StyleProperty, "Card");

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 20, 0) };
        text.Children.Add(Ui.Text(title, 14));
        _description = Ui.Muted(description);
        _description.Visibility = description.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        text.Children.Add(_description);
        grid.Children.Add(text);
        if (control is not null)
        {
            control.VerticalAlignment = VerticalAlignment.Center;
            AutomationProperties.SetName(control, title);
            Grid.SetColumn(control, 1);
            grid.Children.Add(control);
        }
        Child = grid;
    }

    public string Description
    {
        get => _description.Text;
        set { _description.Text = value; _description.Visibility = value.Length == 0 ? Visibility.Collapsed : Visibility.Visible; }
    }

    public bool Matches(string[] words) => words.All(_search.Contains);

    /// <summary>Briefly outlines the row after a search jump.</summary>
    public async void Flash()
    {
        SetResourceReference(BorderBrushProperty, "AccentFillColorDefaultBrush");
        await Task.Delay(1400);
        SetResourceReference(BorderBrushProperty, "CardStrokeColorDefaultBrush");
    }
}

/// <summary>Small helpers for building UI in code.</summary>
public static class Ui
{
    public static TextBlock Text(string text, double size = 14, FontWeight? weight = null)
    {
        var t = new TextBlock { Text = text, FontSize = size, FontWeight = weight ?? FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        t.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
        return t;
    }

    public static TextBlock Muted(string text)
    {
        var t = Text(text, 12);
        t.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        return t;
    }

    public static Button Button(string text, Action click, bool accent = false)
    {
        var b = new Button { Content = text, MinWidth = 84 };
        if (accent) b.SetResourceReference(FrameworkElement.StyleProperty, "AccentButtonStyle");
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Lays controls out left to right with a gap.</summary>
    public static StackPanel Across(params FrameworkElement[] items)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        for (int i = 0; i < items.Length; i++)
        {
            if (i > 0) items[i].Margin = new Thickness(8, 0, 0, 0);
            p.Children.Add(items[i]);
        }
        return p;
    }

    public static bool Confirm(string message, string title = "Blimpstrap") =>
        MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public static void Warn(string message) =>
        MessageBox.Show(message, "Blimpstrap", MessageBoxButton.OK, MessageBoxImage.Warning);

    /// <summary>Runs a button action and shows what went wrong instead of failing silently.</summary>
    public static void Try(Action action)
    {
        try { action(); }
        catch (Exception ex) { Core.Logger.Write(ex, "Action failed"); Warn(ex.Message); }
    }

    public static void Open(string target) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true });

    public static void ApplyTheme(string theme)
    {
        Application.Current.ThemeMode = theme switch
        {
            "Light" => ThemeMode.Light,
            "Dark" => ThemeMode.Dark,
            _ => ThemeMode.System,
        };
        Look.Apply(theme);
    }
}
