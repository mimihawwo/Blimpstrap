using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mimistrap.Core;
using Mimistrap.Loaders;

namespace Mimistrap.Views.Pages;

/// <summary>Switches that add or remove a shortcut at once, arranged like Bloxstrap's, with names and icons folded away below.</summary>
public class ShortcutsPage : SettingsPage
{
    public override string Title => "Shortcuts";
    public override string Group => "Main";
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
        var roblox = new Entry(this, "Launch Roblox", "-player", "Roblox", "late-2015");
        var app = new Entry(this, "Blimpstrap settings", "", "Blimpstrap", "mimistrap");
        foreach (var (where, box) in new (string, Func<Entry, CheckBox>)[] { ("Desktop", e => e.Desktop), ("Start menu", e => e.Start) })
        {
            Section(where);
            Beside(() => { foreach (var e in new[] { roblox, app }) Row(e.Title, "", box(e), "shortcut icon"); });
        }
        Fold("Names and icons", "", () =>
        {
            foreach (var e in new[] { roblox, app }) Row(e.Title, "", Ui.Across(e.Name, e.Icon), "shortcut icon name rename");
        });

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

    /// <summary>The switches, name and icon of one kind of shortcut.</summary>
    private sealed class Entry
    {
        public string Title { get; }
        public CheckBox Desktop { get; } = new() { Style = (Style)Application.Current.Resources["Switch"] };
        public CheckBox Start { get; } = new() { Style = (Style)Application.Current.Resources["Switch"] };
        public TextBox Name { get; } = new() { Width = 200 };
        public ComboBox Icon { get; }

        private readonly string _arguments;
        private readonly Func<(string Id, string? Path)> _selected;
        private bool _filling;

        public Entry(ShortcutsPage page, string title, string arguments, string defaultName, string defaultIcon)
        {
            (Title, _arguments, Name.Text) = (title, arguments, defaultName);
            Icon = IconPicker.Create(defaultIcon, null, out _selected, (_, _) => { if (Desktop.IsChecked == true || Start.IsChecked == true) Rebuild(); });
            Desktop.Click += (_, _) => Rebuild();
            Start.Click += (_, _) => Rebuild();
            Name.LostKeyboardFocus += (_, _) => Renamed();
            Name.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) Renamed(); };
            page.Refresh += Fill;
        }

        private List<Shortcut> Mine(List<Shortcut> all) => all.Where(s => s.Arguments == _arguments).ToList();
        private (CheckBox Box, string Folder)[] Spots => [(Desktop, Shortcuts.Desktop), (Start, Shortcuts.StartMenu)];
        private void Renamed() { if (Mine(Shortcuts.Ours()) is { Count: > 0 } m && m[0].Name != Name.Text.Trim()) Rebuild(); }

        private void Rebuild()
        {
            if (_filling) return;
            Ui.Try(() =>
            {
                var old = Mine(Shortcuts.Ours());
                var (id, custom) = _selected();
                foreach (var (box, folder) in Spots)
                {
                    // the new one first: when the name is taken, the old shortcut is still there
                    var made = box.IsChecked == true ? Shortcuts.Create(folder, Name.Text, _arguments, IconLibrary.IcoFile(id, custom)) : null;
                    foreach (var s in old.Where(s => Paths.Same(s.Folder, folder) && !Paths.Same(s.File, made))) File.Delete(s.File);
                }
            });
            Fill(Shortcuts.Ours());
        }

        private void Fill(List<Shortcut> all)
        {
            _filling = true;
            var mine = Mine(all);
            foreach (var (box, folder) in Spots) box.IsChecked = mine.Any(s => Paths.Same(s.Folder, folder));
            if (mine.FirstOrDefault() is { } first)
            {
                Name.Text = first.Name;
                IconPicker.Select(Icon, Path.GetFileNameWithoutExtension(first.Icon), first.Icon);
            }
            _filling = false;
        }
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
