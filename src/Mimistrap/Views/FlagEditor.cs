using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
using Mimistrap.Core;

namespace Mimistrap.Views;

public class FlagRow
{
    public required string Name { get; init; }
    public required string Value { get; set; }
    public string Status => FlagCatalog.Label(FlagCatalog.Status(Name));
    /// <summary>Whether one of the settings above the list currently accounts for this flag.</summary>
    public required string From { get; init; }
}

/// <summary>Table of all FastFlags with import, export, search and undo.</summary>
public class FlagEditor : UserControl
{
    private readonly Settings _settings;
    private readonly Action _changed;
    private readonly ObservableCollection<FlagRow> _rows = new();
    private readonly DataGrid _grid;
    private readonly TextBox _search = new() { Width = 200 };
    private readonly ComboBox _filter = new() { ItemsSource = new[] { "All flags", "Added by me", "Ignored by Roblox" }, SelectedIndex = 0, MinWidth = 150 };
    private readonly TextBlock _count = Ui.Muted("");
    private readonly Button _undo;
    private readonly Stack<string> _history = new();

    public FlagEditor(Settings settings, Action changed)
    {
        _settings = settings;
        _changed = changed;
        _undo = Ui.Button("Undo", Undo);
        _undo.IsEnabled = false;

        _grid = new DataGrid
        {
            AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false, HeadersVisibility = DataGridHeadersVisibility.Column,
            MinHeight = 160, MaxHeight = 380, SelectionMode = DataGridSelectionMode.Extended, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
        };
        System.Windows.Automation.AutomationProperties.SetName(_grid, "FastFlags");
        _grid.Columns.Add(new DataGridTextColumn { Header = "Name", Binding = new Binding("Name"), IsReadOnly = true, Width = new DataGridLength(3, DataGridLengthUnitType.Star) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Value", Binding = new Binding("Value"), Width = new DataGridLength(1.1, DataGridLengthUnitType.Star) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Status", Binding = new Binding("Status"), IsReadOnly = true, Width = 150 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Set by", Binding = new Binding("From"), IsReadOnly = true, Width = 110 });
        _grid.CellEditEnding += CellEdited;
        _grid.PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Delete && e.OriginalSource is not TextBox) { Delete(); e.Handled = true; } };

        var view = CollectionViewSource.GetDefaultView(_rows);
        view.Filter = o => o is FlagRow r
            && r.Name.Contains(_search.Text.Trim(), StringComparison.OrdinalIgnoreCase)
            && (_filter.SelectedIndex != 1 || r.From == "You")
            && (_filter.SelectedIndex != 2 || FlagCatalog.Status(r.Name) == FlagStatus.Ignored);
        view.SortDescriptions.Add(new SortDescription("Name", ListSortDirection.Ascending));
        _grid.ItemsSource = view;
        _search.TextChanged += (_, _) => view.Refresh();
        _filter.SelectionChanged += (_, _) => view.Refresh();
        System.Windows.Automation.AutomationProperties.SetName(_search, "Search flags");
        System.Windows.Automation.AutomationProperties.SetName(_filter, "Filter flags");

        var top = new WrapPanel();
        var others = OtherLaunchers.Find().Select(o => (FrameworkElement)Ui.Button($"From {o.Name}", () => ReadFile(o.File)));
        foreach (var e in new FrameworkElement[]
        {
            Ui.Button("Import file", ImportFile), Ui.Button("Paste", () => Import(Clipboard.ContainsText() ? Clipboard.GetText() : "")),
            Ui.Button("Export", Export), Ui.Button("Copy", () => Clipboard.SetText(Flags.Export(_settings.FastFlags))),
            Ui.Button("Add", AddFlag), Ui.Button("Delete selected", Delete), _undo,
        }.Concat(others)) { e.Margin = new Thickness(0, 0, 8, 8); top.Children.Add(e); }
        var filters = Ui.Across(_search, _filter, _count);
        _count.VerticalAlignment = VerticalAlignment.Center;
        filters.Margin = new Thickness(0, 0, 0, 8);
        Content = new StackPanel { Children = { top, filters, _grid } };
        Reload();
    }

    public void Commit() => _grid.CommitEdit(DataGridEditingUnit.Row, true);

    public void Reload()
    {
        _rows.Clear();
        foreach (var (k, v) in _settings.FastFlags) _rows.Add(new FlagRow { Name = k, Value = Flags.Text(v), From = EnginePresets.Sets(_settings.FastFlags, k) ? "Setting above" : "You" });
        var ignored = _rows.Count(r => FlagCatalog.Status(r.Name) == FlagStatus.Ignored);
        _count.Text = _rows.Count == 0 ? "No flags set" : ignored == 0 ? $"{_rows.Count} set" : $"{_rows.Count} set, {ignored} ignored by Roblox";
    }

    /// <summary>Remembers the current flags so any change can be undone.</summary>
    public void Remember()
    {
        _history.Push(_settings.FastFlags.ToJsonString());
        _undo.IsEnabled = true;
    }

    private void Undo()
    {
        if (!_history.TryPop(out var json)) return;
        _settings.FastFlags = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
        _undo.IsEnabled = _history.Count > 0;
        Done();
    }

    private void Done() { Reload(); _changed(); }

    private void CellEdited(object? sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit || e.Row.Item is not FlagRow row || e.EditingElement is not TextBox box) return;
        var old = _settings.FastFlags[row.Name];
        if (Flags.Text(old) == box.Text) return;
        Remember();
        _settings.FastFlags[row.Name] = Flags.Retype(old, box.Text.Trim());
        Dispatcher.BeginInvoke(Done); // after the grid has finished its own commit
    }

    private void Delete()
    {
        var names = _grid.SelectedItems.OfType<FlagRow>().Select(r => r.Name).ToList();
        if (names.Count == 0) return;
        Remember();
        foreach (var n in names) _settings.FastFlags.Remove(n);
        Done();
    }

    private void AddFlag()
    {
        var name = new TextBox { Width = 420 };
        var value = new TextBox { Width = 420, Margin = new Thickness(0, 0, 0, 4) };
        System.Windows.Automation.AutomationProperties.SetName(name, "Flag name");
        System.Windows.Automation.AutomationProperties.SetName(value, "Value");
        if (!Dialogs.Ask(this, "Add a flag", "Add", Ui.Text("Name"), name, Ui.Text("Value"), value)) return;
        var n = name.Text.Trim();
        if (n.Length == 0) return;
        if (n.StartsWith('{') || n.StartsWith('"')) { Import(n); return; } // pasted JSON by habit
        Remember();
        _settings.FastFlags[n] = value.Text.Trim();
        Done();
    }

    private void ImportFile()
    {
        var dlg = new OpenFileDialog { Title = "Import FastFlags", Filter = "FastFlags (*.json;*.txt)|*.json;*.txt|All files|*.*" };
        if (dlg.ShowDialog() == true) ReadFile(dlg.FileName);
    }

    private void ReadFile(string file)
    {
        try
        {
            if (new FileInfo(file).Length > 5_000_000) { Ui.Warn("That file is too large to be a FastFlag list."); return; }
            Import(File.ReadAllText(file));
        }
        catch (IOException ex) { Ui.Warn($"The file could not be read:\n\n{ex.Message}"); }
    }

    private void Import(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) { Ui.Warn("There is no text to paste. Copy the FastFlag JSON first."); return; }
        FlagImport import;
        try { import = FlagImport.Read(text, _settings.FastFlags); }
        catch (FormatException ex) { Ui.Warn(ex.Message + "\n\nNothing was changed."); return; }

        if (import.Added.Count + import.Changed.Count == 0)
        {
            MessageBox.Show(import.Same.Count > 0 ? "You already have all of these flags." : "There are no flags in this text.", "Mimistrap");
            return;
        }

        var lines = new List<string>();
        lines.AddRange(import.Added.Select(a => $"+ {a.Key} = {Flags.Text(a.Value)}{Note(a.Key)}"));
        lines.AddRange(import.Changed.Select(c => $"~ {c.Key}: {c.Value.Old} → {Flags.Text(c.Value.New)}{Note(c.Key)}"));
        var summary = new List<string> { $"{import.Added.Count} new", $"{import.Changed.Count} changed", $"{import.Same.Count} already set" };
        if (import.Duplicates.Count > 0) summary.Add($"{import.Duplicates.Count} listed twice (the last value is used)");
        if (import.Skipped.Count > 0) summary.Add($"{import.Skipped.Count} skipped (not a simple value)");

        var list = new TextBox { Text = string.Join('\n', lines), IsReadOnly = true, Height = 280, Width = 640, FontFamily = new System.Windows.Media.FontFamily("Consolas"), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
        System.Windows.Automation.AutomationProperties.SetName(list, "Changes");
        var note = Ui.Muted(import.Ignored > 0 ? $"{import.Ignored} of these are not on Roblox's accepted list, so Roblox will ignore them. They are still saved." : "");
        if (!Dialogs.Ask(this, "Import FastFlags", "Import", Ui.Text(string.Join(", ", summary)), list, note)) return;
        Remember();
        import.ApplyTo(_settings.FastFlags);
        Done();

        static string Note(string name) => FlagCatalog.Status(name) == FlagStatus.Ignored ? "   (ignored by Roblox)" : "";
    }

    private void Export()
    {
        var dlg = new SaveFileDialog { Title = "Export FastFlags", Filter = "JSON (*.json)|*.json", FileName = "FastFlags.json" };
        if (dlg.ShowDialog() == true) File.WriteAllText(dlg.FileName, Flags.Export(_settings.FastFlags));
    }
}

public static class Dialogs
{
    /// <summary>Simple modal window with content, an action button and Cancel.</summary>
    public static bool Ask(DependencyObject owner, string title, string action, params FrameworkElement[] content)
    {
        var body = new StackPanel { Margin = new Thickness(20) };
        foreach (var c in content) { if (c.Margin == default) c.Margin = new Thickness(0, 0, 0, 8); body.Children.Add(c); }
        var w = new Window
        {
            Title = title, Owner = Window.GetWindow(owner), Content = body, SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
        };
        var ok = Ui.Button(action, () => w.DialogResult = true, accent: true);
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 84 };
        ok.IsDefault = true;
        var bar = Ui.Across(ok, cancel);
        bar.HorizontalAlignment = HorizontalAlignment.Right;
        bar.Margin = new Thickness(0, 10, 0, 0);
        body.Children.Add(bar);
        w.Loaded += (_, _) => content.OfType<TextBox>().FirstOrDefault(t => !t.IsReadOnly)?.Focus();
        return w.ShowDialog() == true;
    }
}
