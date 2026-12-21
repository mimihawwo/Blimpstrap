using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class GamesPage : SettingsPage
{
    public override string Title => "Recent games";
    public override string Group => "Play";
    public override string Glyph => "\uE81C";

    private readonly StackPanel _history = new();

    public GamesPage(Settings settings) : base(settings, "Games you played in the last five days. The list stays on this PC.")
    {
        Toggle("Remember games", "Only the name, place and time. Never the server or your account.", () => Settings.KeepHistory, v => Settings.KeepHistory = v, "history rejoin");
        Add(_history);
    }

    public override void OnShown()
    {
        _history.Children.Clear();
        var all = History.Load();
        if (all.Count == 0) { _history.Children.Add(Ui.Muted("Games show up here after you play through Blimpstrap.")); return; }
        foreach (var e in all.Take(12))
        {
            var link = Shortcuts.GameUri(e.PlaceId);
            var row = new DockPanel { Margin = new Thickness(2, 3, 2, 3) };
            var actions = Ui.Across(
                Ui.Button("Copy link", () => Clipboard.SetText($"https://www.roblox.com/games/{e.PlaceId}")),
                Ui.Button("Play again", () => System.Diagnostics.Process.Start(Paths.Executable, link)));
            DockPanel.SetDock(actions, Dock.Right);
            row.Children.Add(actions);
            var text = Ui.Text($"{e.Name}   ", 13);
            text.VerticalAlignment = VerticalAlignment.Center;
            text.Inlines.Add(new System.Windows.Documents.Run(e.JoinedAt.ToLocalTime().ToString("ddd HH:mm")) { FontSize = 11, Foreground = Brushes.Gray });
            row.Children.Add(text);
            _history.Children.Add(row);
        }
        var clear = Ui.Button("Clear history", () => { History.Clear(); OnShown(); });
        clear.HorizontalAlignment = HorizontalAlignment.Left;
        clear.Margin = new Thickness(0, 8, 0, 0);
        _history.Children.Add(clear);
    }
}
