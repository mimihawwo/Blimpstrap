using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Mimistrap.Views;

/// <summary>One settings page. Rows register themselves so the sidebar search can find them.</summary>
public abstract class SettingsPage : UserControl
{
    public abstract string Title { get; }
    /// <summary>Part of the sidebar: "Main", "Roblox" or "App". Pages with a <see cref="ParentPage"/> are not in the sidebar.</summary>
    public abstract string Group { get; }
    /// <summary>Title of the page this one opens from. It gets a Back button.</summary>
    public virtual string? ParentPage => null;
    /// <summary>Segoe Fluent Icons glyph.</summary>
    public abstract string Glyph { get; }

    protected Core.Settings Settings { get; }
    public List<SettingRow> Rows { get; } = new();
    private readonly StackPanel _body = new() { Margin = new Thickness(28, 18, 28, 24), MaxWidth = 980 };
    private readonly ScrollViewer _scroll;
    private Panel _into; // the page, or the folded part that is being filled
    private string _section = "";

    protected SettingsPage(Core.Settings settings, string subtitle, bool header = true)
    {
        Settings = settings;
        _scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _body };
        Content = _scroll;
        _into = _body;
        if (ParentPage is { } parent)
        {
            var back = new Button { Content = $"‹  {parent}", HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(10, 4, 12, 5), Margin = new Thickness(0, 2, 0, 8) };
            back.Click += (_, _) => (Window.GetWindow(this) as MainWindow)?.GoToPage(parent);
            _body.Children.Add(back);
        }
        if (!header) return;
        _body.Children.Add(new StackPanel { Margin = new Thickness(0, 2, 0, 14), Children = { Ui.Text(Title, 28, FontWeights.SemiBold) } });
        if (subtitle.Length > 0) ((Panel)_body.Children[^1]).Children.Add(Ui.Muted(subtitle, 13));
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
        _into.Children.Add(t);
        if (help is null) return;
        var h = Ui.Muted(help);
        h.Margin = new Thickness(0, 0, 0, 8);
        _into.Children.Add(h);
    }

    /// <summary>A closed card that opens to show the rows added by <paramref name="fill"/>. For things few people need.</summary>
    /// <param name="section">What the search shows as the place of the rows. Null = the title.</param>
    protected Expander Fold(string title, string description, Action fill, string? section = null)
    {
        var words = new StackPanel { Margin = new Thickness(4, 4, 0, 5), Children = { Ui.Text(title) } };
        if (description.Length > 0) words.Children.Add(Ui.Muted(description));
        var inside = new StackPanel();
        var fold = new Expander { Header = words, Content = inside, Margin = new Thickness(0, 0, 0, 7) };
        AutomationProperties.SetName(fold, title);
        var (outer, before) = (_into, _section);
        outer.Children.Add(fold);
        (_into, _section) = (inside, section ?? title);
        try { fill(); } finally { (_into, _section) = (outer, before); }
        return fold;
    }

    /// <summary>Puts the rows added by <paramref name="fill"/> next to each other, like Bloxstrap's shortcut switches.</summary>
    protected void Beside(Action fill)
    {
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
        var outer = _into;
        outer.Children.Add(grid);
        _into = grid;
        try { fill(); } finally { _into = outer; }
        for (int i = 0; i < grid.Children.Count; i++)
            ((FrameworkElement)grid.Children[i]).Margin = new Thickness(i == 0 ? 0 : 4, 0, i == grid.Children.Count - 1 ? 0 : 4, 7);
    }

    /// <summary>A card that opens another page.</summary>
    protected SettingRow Link(string title, string description, string page, string keywords = "")
    {
        var arrow = new TextBlock { Text = "\uE76C", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 13, Margin = new Thickness(0, 0, 4, 0) };
        var open = new Button { Content = arrow, Padding = new Thickness(9, 8, 5, 8), Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
        void Go() => (Window.GetWindow(this) as MainWindow)?.GoToPage(page);
        open.Click += (_, _) => Go();
        var row = Row(title, description, open, keywords);
        row.Cursor = System.Windows.Input.Cursors.Hand;
        row.MouseLeftButtonUp += (_, _) => Go();
        return row;
    }

    /// <summary>Card with title and description on the left and a control on the right.</summary>
    protected SettingRow Row(string title, string description, FrameworkElement? control = null, string keywords = "")
    {
        var row = new SettingRow(this, _section, title, description, control, keywords);
        Rows.Add(row);
        _into.Children.Add(row);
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
    protected T Add<T>(T element) where T : UIElement { _into.Children.Add(element); return element; }

    /// <summary>Slider with its value next to it. Reports each step while it moves.</summary>
    protected SettingRow Slide(string title, string description, double min, double max, double step, Func<double> get, Action<double> set, Func<double, string> show, string keywords = "")
    {
        var text = Ui.SliderValue(show(get()));
        var slider = new Slider { Width = 200, Minimum = min, Maximum = max, TickFrequency = step, IsSnapToTickEnabled = true, SmallChange = step, LargeChange = step, Value = get() };
        AutomationProperties.SetName(slider, title);
        slider.ValueChanged += (_, e) => { text.Text = show(e.NewValue); set(e.NewValue); };
        return Row(title, description, Ui.Across(text, slider), keywords);
    }

    public void ScrollTo(SettingRow row)
    {
        for (DependencyObject? up = row; up is not null; up = LogicalTreeHelper.GetParent(up)) if (up is Expander fold) fold.IsExpanded = true;
        UpdateLayout();
        // not BringIntoView: a fold that has just opened slides its rows in, and that would lead to the wrong place
        double y = row.TranslatePoint(default, _scroll).Y, room = _scroll.ViewportHeight - row.ActualHeight;
        if (y < 0 || y > room) _scroll.ScrollToVerticalOffset(_scroll.VerticalOffset + y - Math.Max(0, room / 3));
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
    private readonly DockPanel _title;

    public SettingRow(SettingsPage page, string section, string title, string description, FrameworkElement? control, string keywords)
    {
        Page = page; Section = section; Title = title; Control = control;
        _search = $"{page.Title} {section} {title} {description} {keywords}".ToLowerInvariant();
        SetResourceReference(StyleProperty, "Card");

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 20, 0) };
        _title = new DockPanel { LastChildFill = false, Children = { Ui.Text(title, 14) } };
        text.Children.Add(_title);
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

    /// <summary>Puts something under the texts, at the full width of the card.</summary>
    public SettingRow Below(FrameworkElement element)
    {
        var top = (FrameworkElement)Child;
        Child = null;
        Child = new StackPanel { Children = { top, element } };
        return this;
    }

    /// <summary>Hides or shows the row. Hidden rows are not found by the search either.</summary>
    public bool Shown { get => Visibility == Visibility.Visible; set => Visibility = value ? Visibility.Visible : Visibility.Collapsed; }

    /// <summary>A small (?) after the title. Pointing at it or clicking it shows the text.</summary>
    public SettingRow Help(string text)
    {
        var words = Ui.Text(text, 12.5);
        words.MaxWidth = 320;
        var card = new Border { Child = words, Padding = new Thickness(12, 9, 12, 10), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1) };
        card.SetResourceReference(Border.BackgroundProperty, "SolidBackgroundFillColorBaseBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "ControlStrongStrokeColorDefaultBrush");
        var mark = new Button
        {
            Content = new TextBlock { Text = "\uE9CE", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 13 },
            Padding = new Thickness(3), Margin = new Thickness(5, 0, 0, 0), Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            MinWidth = 0, MinHeight = 0, VerticalAlignment = VerticalAlignment.Center, Cursor = System.Windows.Input.Cursors.Help,
        };
        AutomationProperties.SetName(mark, $"{Title}: help");
        AutomationProperties.SetHelpText(mark, text);
        var popup = new System.Windows.Controls.Primitives.Popup { Child = card, PlacementTarget = mark, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, AllowsTransparency = true, StaysOpen = true, VerticalOffset = 4 };
        mark.MouseEnter += (_, _) => popup.IsOpen = true;
        mark.MouseLeave += (_, _) => popup.IsOpen = false;
        mark.LostKeyboardFocus += (_, _) => popup.IsOpen = false;
        mark.Click += (_, _) => popup.IsOpen = true;
        _title.Children.Add(mark);
        _title.Children.Add(popup);
        return this;
    }

    public bool Matches(string[] words) => Shown && words.All(_search.Contains);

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

    public static TextBlock Muted(string text, double size = 12)
    {
        var t = Text(text, size);
        t.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        return t;
    }

    /// <summary>The value of a slider. It goes on the left of it and ends right before it, so the slider lines up with the other controls.</summary>
    public static TextBlock SliderValue(string text = "")
    {
        var t = Text(text);
        t.Width = 120;
        t.TextAlignment = TextAlignment.Right;
        t.VerticalAlignment = VerticalAlignment.Center;
        t.Margin = new Thickness(0, 0, 4, 0);
        return t;
    }

    /// <summary>A plain icon from Windows' own icon font.</summary>
    public static TextBlock Glyph(string glyph, double size)
    {
        var t = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = size, VerticalAlignment = VerticalAlignment.Center };
        t.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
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

    /// <summary>Opens a window in front of everything else. Windows often puts a new program behind the one that was used last.</summary>
    public static T InFront<T>(T window) where T : Window
    {
        if (Screenshots.Active) return window;
        window.Topmost = true;
        window.ContentRendered += (_, _) => { window.Activate(); window.Topmost = false; };
        return window;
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

    private static string _colours = "blimp";
    /// <param name="colours">Id of an <see cref="AppColours"/>. Null keeps the current ones.</param>
    public static void ApplyTheme(string theme, string? colours = null)
    {
        Application.Current.ThemeMode = theme switch
        {
            "Light" => ThemeMode.Light,
            "Dark" => ThemeMode.Dark,
            _ => ThemeMode.System,
        };
        Look.Apply(theme, colours ?? _colours);
        _colours = colours ?? _colours;
    }
}
