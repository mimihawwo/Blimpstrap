using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

public class ModsPage : SettingsPage
{
    public override string Title => "Mod packs";
    public override string Group => "Main";
    public override string? ParentPage => "Mods";
    public override string Glyph => "\uE7FC";

    private readonly StackPanel _list = new();
    private readonly SettingRow _addRow;
    private List<ModPack> Packs => Settings.Mods.Packs;

    public ModsPage(Settings settings) : base(settings, "Change Roblox's textures, sounds and fonts with packs made by you or others.")
    {
        _addRow = Row("Add a mod pack", "Pick a ZIP file or a folder, or drop them anywhere on this page.",
            Ui.Across(Ui.Button("Add ZIP", AddZip, accent: true), Ui.Button("Add folder", AddFolder)), "import mods textures sounds drag drop");

        Section("Your packs", "Used from top to bottom. When two packs change the same file, the lower one wins.");
        Add(_list);

        Section("Single files");
        Toggle("Use files from the Mods folder", "For files you place by hand. They win over every pack.",
            () => Settings.ApplyModifications, v => Settings.ApplyModifications = v, "textures cursor font sound loose");
        Row("Mods folder", "Use the same folders as Roblox, for example content\\sounds.",
            Ui.Button("Open folder", () => { Paths.EnsureCreated(); Ui.Open(Paths.Modifications); }));

        AllowDrop = true;
        Background = System.Windows.Media.Brushes.Transparent; // so empty space accepts drops too
        DragOver += (_, e) =>
        {
            e.Effects = _addRow.IsEnabled && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        Drop += async (_, e) => { if (_addRow.IsEnabled && e.Data.GetData(DataFormats.FileDrop) is string[] paths) await ImportAsync(paths); };
    }

    public override void OnShown() => ShowPacks();

    private async void AddZip()
    {
        var dlg = new OpenFileDialog { Title = "Choose mod packs", Filter = "ZIP files (*.zip)|*.zip", Multiselect = true };
        if (dlg.ShowDialog() == true) await ImportAsync(dlg.FileNames);
    }

    private async void AddFolder()
    {
        var dlg = new OpenFolderDialog { Title = "Choose the folder of a mod pack" };
        if (dlg.ShowDialog() == true) await ImportAsync([dlg.FolderName]);
    }

    private async Task ImportAsync(string[] paths)
    {
        var text = _addRow.Description;
        _addRow.IsEnabled = false;
        _addRow.Description = "Adding...";
        var errors = new List<string>();
        foreach (var path in paths)
        {
            try { Packs.Add(await Task.Run(() => ModPacks.Import(path))); }
            catch (Exception ex)
            {
                Logger.Write(ex, "Mod pack import failed");
                errors.Add($"{Path.GetFileName(path)}: {ex.Message}");
            }
        }
        _addRow.Description = text;
        _addRow.IsEnabled = true;
        ShowPacks();
        if (errors.Count > 0) Ui.Warn("Some packs could not be added:\n\n" + string.Join("\n\n", errors));
    }

    private void ShowPacks()
    {
        _list.Children.Clear();
        if (Packs.Count == 0)
        {
            var empty = Ui.Muted("No packs yet. Add a ZIP file or a folder to get started.");
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            var box = new Border { Child = empty, Padding = new Thickness(16, 28, 16, 28) };
            box.SetResourceReference(StyleProperty, "Card");
            _list.Children.Add(box);
            return;
        }
        List<ModConflict> conflicts;
        try { conflicts = ModPacks.Conflicts(Settings.Mods); }
        catch (Exception ex) { Logger.Write(ex, "Pack folders could not be read"); conflicts = new(); }
        foreach (var pack in Packs) _list.Children.Add(Card(pack, conflicts));
    }

    private Border Card(ModPack pack, List<ModConflict> conflicts)
    {
        int index = Packs.IndexOf(pack);
        var toggle = new CheckBox { Style = (Style)Application.Current.Resources["Switch"], IsChecked = pack.Enabled };
        toggle.Click += (_, _) => { pack.Enabled = toggle.IsChecked == true; ShowPacks(); };
        AutomationProperties.SetName(toggle, $"Use {pack.Name}");

        var name = new TextBox { Text = pack.Name, MaxLength = 80, MaxWidth = 320, HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 160 };
        AutomationProperties.SetName(name, "Pack name");
        name.TextChanged += (_, _) => { if (name.Text.Trim().Length > 0) pack.Name = name.Text.Trim(); };
        name.LostFocus += (_, _) => name.Text = pack.Name;

        var text = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
        text.Children.Add(name);
        foreach (var line in Lines(pack, conflicts))
        {
            var t = Ui.Muted(line.Text);
            t.Margin = new Thickness(2, 4, 0, 0);
            if (line.Files is not null) t.ToolTip = line.Files;
            text.Children.Add(t);
        }

        var buttons = Ui.Across(
            Icon("\uE74A", "Move up", () => Move(index, -1), index > 0),
            Icon("\uE74B", "Move down", () => Move(index, 1), index < Packs.Count - 1),
            Icon("\uE838", "Open folder", () => Ui.Open(ModPacks.Folder(pack)), Directory.Exists(ModPacks.Folder(pack))),
            Icon("\uE74D", "Remove", () => Remove(pack)),
            toggle);
        buttons.VerticalAlignment = VerticalAlignment.Center;
        toggle.Margin = new Thickness(16, 0, 0, 0);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(buttons, 1);
        grid.Children.Add(text);
        grid.Children.Add(buttons);
        var card = new Border { Child = grid };
        card.SetResourceReference(StyleProperty, "Card");
        return card;
    }

    private static IEnumerable<(string Text, string? Files)> Lines(ModPack pack, List<ModConflict> conflicts)
    {
        if (!Directory.Exists(ModPacks.Folder(pack))) { yield return ("The files of this pack are missing. Remove it and add it again.", null); yield break; }
        var files = ModPacks.Files(pack).Count;
        yield return (files == 1 ? "1 file" : $"{files} files", null);
        // only what this pack loses, so each clash is told once
        foreach (var winner in conflicts.Where(c => c.Packs.Contains(pack) && c.Packs[^1] != pack).GroupBy(c => c.Packs[^1]))
        {
            var lost = winner.Select(c => c.File).ToList();
            yield return ($"{(lost.Count == 1 ? "1 file is" : $"{lost.Count} files are")} replaced by {winner.Key.Name}",
                string.Join('\n', lost.Take(20)) + (lost.Count > 20 ? "\n..." : ""));
        }
    }

    private static Button Icon(string glyph, string name, Action click, bool enabled = true)
    {
        var b = new Button
        {
            Content = new TextBlock { Text = glyph, FontFamily = new System.Windows.Media.FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 14 },
            Padding = new Thickness(9, 7, 9, 7), ToolTip = name, IsEnabled = enabled,
        };
        AutomationProperties.SetName(b, name);
        b.Click += (_, _) => click();
        return b;
    }

    private void Move(int index, int by)
    {
        (Packs[index], Packs[index + by]) = (Packs[index + by], Packs[index]);
        ShowPacks();
    }

    private void Remove(ModPack pack)
    {
        if (!Ui.Confirm($"Remove {pack.Name}?")) return;
        Packs.Remove(pack);
        Settings.Mods.Removed.Add(pack.Id);
        ShowPacks();
    }
}
