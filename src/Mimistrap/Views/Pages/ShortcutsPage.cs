using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mimistrap.Core;
using Mimistrap.Loaders;

namespace Mimistrap.Views.Pages;

/// <summary>Switches that add or remove a shortcut at once, with its name and icon folded away below.</summary>
public class ShortcutsPage : SettingsPage
{
    public override string Title => "Shortcuts";
    public override string Group => "Play";
    public override string Glyph => "\uE71B";

    private event Action<List<Shortcut>>? Refresh;
    private readonly StackPanel _games = new();
    private readonly TextBox _game = new() { Width = 330 }, _gameName = new() { Width = 220 };
    private readonly Image _picture = new() { Width = 84, Height = 84, Stretch = Stretch.UniformToFill };
    private readonly TextBlock _found = Ui.Text("", 14);
    private readonly Button _create, _play;
    private readonly System.Windows.Threading.DispatcherTimer _typing = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private long? _place;

    public ShortcutsPage(Settings settings) : base(settings, "Turn one on and it appears right away. Turn it off and it is gone.")
    {
        Section("Blimpstrap and Roblox");
        Simple("Launch Roblox", "Starts Roblox without the website.", "-player", "Roblox", "late-2015");
        Simple("Blimpstrap settings", "Opens this window.", "", "Blimpstrap", "mimistrap");

        Section("Straight into a game");
        Row("Game", "A roblox.com game link, or the number in it. Private server codes are not saved.", _game, "place id experience link");
        var frame = new Border { Child = _picture, CornerRadius = new CornerRadius(10), Width = 84, Height = 84, Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Top, Clip = new RectangleGeometry(new Rect(0, 0, 84, 84), 10, 10) };
        frame.SetResourceReference(Border.BackgroundProperty, "NavHoverBrush");
        DockPanel.SetDock(frame, Dock.Left);
        AutomationProperties.SetName(_gameName, "Shortcut name");
        _create = Ui.Button("Add to desktop", CreateGame, accent: true);
        _play = Ui.Button("Play now", () => { if (_place is { } id) System.Diagnostics.Process.Start(Paths.Executable, Shortcuts.GameUri(id)); });
        _found.Margin = new Thickness(0, 0, 0, 10);
        var card = new Border { Child = new DockPanel { Children = { frame, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _found, Ui.Across(_gameName, _create, _play) } } } } };
        card.SetResourceReference(StyleProperty, "Card");
        Add(card);
        Add(_games);
        _typing.Tick += (_, _) => { _typing.Stop(); _ = LookUpAsync(); };
        _game.TextChanged += (_, _) => { _place = null; Update(); _typing.Stop(); _typing.Start(); };
        Update();
    }

    public override void OnShown()
    {
        List<Shortcut> all;
        try { all = Shortcuts.Ours(); }
        catch (Exception ex) { Logger.Write(ex, "Shortcuts could not be read"); return; }
        Refresh?.Invoke(all);
        _games.Children.Clear();
        foreach (var s in all.Where(s => s.Arguments.Contains("placeId=")))
            _games.Children.Add(new SettingRow(this, "Straight into a game", s.Name, Paths.Same(s.Folder, Shortcuts.Desktop) ? "On the desktop." : "In the Start menu.",
                Ui.Button("Remove", () => Ui.Try(() => { File.Delete(s.File); OnShown(); })), ""));
    }

    private void Simple(string title, string description, string arguments, string defaultName, string defaultIcon)
    {
        bool filling = false;
        Func<(string Id, string? Path)> selected = null!;
        CheckBox Switch(string where)
        {
            var box = new CheckBox { Style = (Style)Application.Current.Resources["Switch"] };
            AutomationProperties.SetName(box, $"{title}: {where}");
            return box;
        }
        static TextBlock Label(string text) { var l = Ui.Muted(text); l.VerticalAlignment = VerticalAlignment.Center; return l; }

        CheckBox desktop = Switch("desktop"), start = Switch("Start menu");
        var name = new TextBox { Width = 220, Text = defaultName };
        AutomationProperties.SetName(name, $"{title}: name");
        ComboBox icon = null!;
        icon = IconPicker.Create(defaultIcon, null, out selected, (_, _) => { if (desktop.IsChecked == true || start.IsChecked == true) Rebuild(); });

        List<Shortcut> Mine(List<Shortcut> all) => all.Where(s => s.Arguments == arguments).ToList();
        (CheckBox Box, string Folder)[] Spots() => [(desktop, Shortcuts.Desktop), (start, Shortcuts.StartMenu)];

        void Rebuild()
        {
            if (filling) return;
            Ui.Try(() =>
            {
                var old = Mine(Shortcuts.Ours());
                var (id, custom) = selected();
                foreach (var (box, folder) in Spots())
                {
                    // the new one first: when the name is taken, the old shortcut is still there
                    var made = box.IsChecked == true ? Shortcuts.Create(folder, name.Text, arguments, IconLibrary.IcoFile(id, custom)) : null;
                    foreach (var s in old.Where(s => Paths.Same(s.Folder, folder) && !Paths.Same(s.File, made))) File.Delete(s.File);
                }
            });
            Fill(Shortcuts.Ours());
        }

        void Fill(List<Shortcut> all)
        {
            filling = true;
            var mine = Mine(all);
            foreach (var (box, folder) in Spots()) box.IsChecked = mine.Any(s => Paths.Same(s.Folder, folder));
            if (mine.FirstOrDefault() is { } first)
            {
                name.Text = first.Name;
                IconPicker.Select(icon, Path.GetFileNameWithoutExtension(first.Icon), first.Icon);
            }
            filling = false;
        }

        desktop.Click += (_, _) => Rebuild();
        start.Click += (_, _) => Rebuild();
        void Renamed() { if (Mine(Shortcuts.Ours()) is { Count: > 0 } m && m[0].Name != name.Text.Trim()) Rebuild(); }
        name.LostKeyboardFocus += (_, _) => Renamed();
        name.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) Renamed(); };
        Refresh += Fill;

        var second = Label("Start menu");
        var controls = Ui.Across(Label("Desktop"), desktop, second, start);
        second.Margin = new Thickness(22, 0, 0, 0);
        Row(title, description, controls, "shortcut icon desktop start menu name").Margin = new Thickness(0, 0, 0, 2);
        var iconLabel = Label("Icon");
        var fields = Ui.Across(Label("Name"), name, iconLabel, icon);
        iconLabel.Margin = new Thickness(22, 0, 0, 0);
        Add(new Expander { Header = "Name and icon", Margin = new Thickness(0, 0, 0, 14), Content = fields });
    }

    private void Update()
    {
        _create.IsEnabled = _play.IsEnabled = _place is not null;
        if (_place is not null) return;
        _picture.Source = null;
        _found.Text = _game.Text.Trim().Length == 0 ? "Paste a link or number above." : "Looking...";
    }

    private async Task LookUpAsync()
    {
        var text = _game.Text;
        if (text.Trim().Length == 0) return;
        if (Shortcuts.ParsePlaceId(text) is not { } id) { _found.Text = "That is not a Roblox game link or number."; return; }
        var info = await RobloxApi.GetGameInfoAsync(id);
        if (_game.Text != text) return; // changed meanwhile
        _place = id;
        Update();
        _found.Text = info is null ? "Roblox doesn't know this game, or can't be reached. You can still make the shortcut." : $"{info.Name}, by {info.Creator}";
        _gameName.Text = info?.Name ?? "My game";
        if (info?.IconUrl is not { } url) return;
        try
        {
            var bytes = await Http.Client.GetByteArrayAsync(url);
            if (_game.Text != text) return;
            var picture = new BitmapImage();
            picture.BeginInit();
            picture.CacheOption = BitmapCacheOption.OnLoad;
            picture.StreamSource = new MemoryStream(bytes);
            picture.EndInit();
            _picture.Source = picture;
        }
        catch (Exception ex) { Logger.Write(ex, "The game's picture could not be loaded"); }
    }

    private void CreateGame() => Ui.Try(() =>
    {
        if (_place is not { } id) return;
        var icon = _picture.Source is BitmapSource p ? Shortcuts.SaveIcon(p, $"game-{id}") : IconLibrary.IcoFile("late-2015");
        Shortcuts.Create(Shortcuts.Desktop, _gameName.Text, $"\"{Shortcuts.GameUri(id)}\"", icon);
        OnShown();
    });
}
