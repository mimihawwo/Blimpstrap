using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using Microsoft.Win32;
using Mimistrap.Core;

namespace Mimistrap.Views;

public class FlagRow
{
    public required string Name { get; set; }
    public required string Value { get; set; }
    /// <summary>A setting on another page currently accounts for this flag.</summary>
    public bool Preset { get; init; }
    public bool NeedsFleasion => FlagCatalog.Status(Name) == FlagStatus.Ignored;
    /// <summary>What screen readers say for the row.</summary>
    public override string ToString() => $"{Name}, {Value}{(NeedsFleasion ? ", needs Fleasion" : "")}";
}

/// <summary>
/// The Fast Flag Editor. Layout, sizes and table styles follow FastFlagEditorPage.xaml from Bloxstrap 2.9.1,
/// Copyright (c) 2022 pizzaboxer (MIT licence).
/// </summary>
public class FlagEditor : UserControl
{
    private readonly Settings _settings;
    private readonly Action _changed;
    private readonly ObservableCollection<FlagRow> _rows = new();
    private readonly ICollectionView _view;
    private readonly DataGrid _grid = (DataGrid)XamlReader.Parse(GridXaml);
    private readonly TextBox _search = new() { Padding = new Thickness(36, 6, 10, 6) };
    private readonly ToggleButton _presets = new() { Content = "Show preset flags" };
    private readonly Button _delete;
    private readonly TextBlock _emptyTitle = Ui.Text("", 15, FontWeights.SemiBold), _emptyText = Ui.Muted("", 13);
    private readonly StackPanel _empty;
    private readonly Stack<string> _history = new();
    private bool _fleasionOnly;

    private const string GridXaml = """
        <DataGrid xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                  HeadersVisibility="Column" GridLinesVisibility="Horizontal" HorizontalGridLinesBrush="{DynamicResource DividerStrokeColorDefaultBrush}"
                  AutoGenerateColumns="False" CanUserAddRows="False" CanUserDeleteRows="False" CanUserReorderColumns="False" SelectionMode="Extended"
                  Background="Transparent" RowBackground="Transparent" AlternatingRowBackground="Transparent" BorderThickness="0" Padding="0" MinRowHeight="0"
                  AutomationProperties.Name="Fast Flags">
            <DataGrid.ColumnHeaderStyle>
                <Style TargetType="DataGridColumnHeader" BasedOn="{StaticResource {x:Type DataGridColumnHeader}}">
                    <Setter Property="Background" Value="{DynamicResource ControlFillColorTertiaryBrush}"/>
                    <Setter Property="Height" Value="32"/>
                    <Setter Property="Padding" Value="8,0"/>
                    <Setter Property="FontWeight" Value="Normal"/>
                    <Setter Property="VerticalContentAlignment" Value="Center"/>
                    <Setter Property="BorderBrush" Value="{DynamicResource ControlElevationBorderBrush}"/>
                    <Setter Property="BorderThickness" Value="1"/>
                </Style>
            </DataGrid.ColumnHeaderStyle>
            <DataGrid.RowStyle>
                <Style TargetType="DataGridRow">
                    <Setter Property="Background" Value="Transparent"/>
                    <Setter Property="Foreground" Value="{DynamicResource TextFillColorPrimaryBrush}"/>
                    <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
                    <Style.Triggers>
                        <Trigger Property="IsMouseOver" Value="True">
                            <Setter Property="Background" Value="{DynamicResource SubtleFillColorSecondaryBrush}"/>
                        </Trigger>
                    </Style.Triggers>
                </Style>
            </DataGrid.RowStyle>
            <DataGrid.CellStyle>
                <Style TargetType="DataGridCell">
                    <Setter Property="Height" Value="32"/>
                    <Setter Property="Foreground" Value="{DynamicResource TextFillColorPrimaryBrush}"/>
                    <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
                    <Setter Property="Template">
                        <Setter.Value>
                            <ControlTemplate TargetType="DataGridCell">
                                <Grid Background="Transparent">
                                    <Border x:Name="Selected" Background="{DynamicResource AccentFillColorDefaultBrush}" Opacity="0"/>
                                    <Border x:Name="Focus" BorderThickness="1" BorderBrush="Transparent"/>
                                    <ContentPresenter x:Name="Text" Margin="6,0" VerticalAlignment="Center"/>
                                </Grid>
                                <ControlTemplate.Triggers>
                                    <Trigger Property="IsSelected" Value="True">
                                        <Setter TargetName="Selected" Property="Opacity" Value="0.3"/>
                                    </Trigger>
                                    <Trigger Property="IsKeyboardFocused" Value="True">
                                        <Setter TargetName="Focus" Property="BorderBrush" Value="{DynamicResource AccentFillColorDefaultBrush}"/>
                                    </Trigger>
                                    <Trigger Property="IsEditing" Value="True">
                                        <Setter TargetName="Text" Property="Margin" Value="0"/>
                                    </Trigger>
                                </ControlTemplate.Triggers>
                            </ControlTemplate>
                        </Setter.Value>
                    </Setter>
                </Style>
            </DataGrid.CellStyle>
        </DataGrid>
        """;

    public FlagEditor(Settings settings, Action changed)
    {
        _settings = settings;
        _changed = changed;

        var editing = new Style(typeof(TextBox), Application.Current?.TryFindResource(typeof(TextBox)) as Style);
        editing.Setters.Add(new Setter(PaddingProperty, new Thickness(7, 0, 7, 0)));
        editing.Setters.Add(new Setter(MinHeightProperty, 0.0));
        editing.Setters.Add(new Setter(VerticalContentAlignmentProperty, VerticalAlignment.Center));
        _grid.Columns.Add(new NameColumn { Header = "Name", Binding = new Binding("Name"), EditingElementStyle = editing, MinWidth = 144 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Value", Binding = new Binding("Value"), EditingElementStyle = editing, MinWidth = 120, Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        _grid.CellEditEnding += CellEdited;
        _grid.PreviewKeyDown += (_, e) =>
        {
            if (e.OriginalSource is TextBox) return;
            if (e.Key == Key.Delete) { Delete(); e.Handled = true; }
            if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control) { Undo(); e.Handled = true; }
        };

        _view = CollectionViewSource.GetDefaultView(_rows);
        _view.Filter = o => o is FlagRow r
            && r.Name.Contains(_search.Text.Trim(), StringComparison.OrdinalIgnoreCase)
            && (_presets.IsChecked == true || !r.Preset)
            && (!_fleasionOnly || r.NeedsFleasion);
        _view.SortDescriptions.Add(new SortDescription("Name", ListSortDirection.Ascending));
        _grid.ItemsSource = _view;

        _delete = Tool("\uE74D", "Delete selected", Delete);
        if (!SystemParameters.HighContrast)
        {
            _delete.Resources["ButtonBackground"] = Look.Solid(0xC42B1C);
            _delete.Resources["ButtonBackgroundPointerOver"] = Look.Solid(0xB3271A);
            _delete.Resources["ButtonBackgroundPressed"] = Look.Solid(0x9E2217);
        }
        AllowDelete();
        _grid.SelectionChanged += (_, _) => AllowDelete();
        // the switched-on colour of a Windows toggle button is not the app's own
        foreach (var (key, own) in new[] { ("", "Default"), ("PointerOver", "Secondary"), ("Pressed", "Tertiary") })
        {
            if (Application.Current?.TryFindResource($"AccentFillColor{own}Brush") is { } brush) _presets.Resources["ToggleButtonBackgroundChecked" + key] = brush;
            if (Application.Current?.TryFindResource("TextOnAccentFillColorPrimaryBrush") is { } white) _presets.Resources["ToggleButtonForegroundChecked" + key] = white;
        }
        _presets.Click += (_, _) => Refresh();
        _presets.ToolTip = "Flags that come from the settings on other pages";

        var bar = new WrapPanel();
        foreach (var b in new FrameworkElement[]
        {
            Tool("\uE72B", "Back", () => (Window.GetWindow(this) as MainWindow)?.GoToPage("Fast Flags")),
            Tool("\uE710", "Add new", Add), _delete, _presets, Tool("\uEDE1", "Export JSON", Export),
        }) { b.Height = 32; b.Margin = new Thickness(0, 0, 12, 16); bar.Children.Add(b); }
        var more = new Button { Content = Icon("\uE712"), Height = 32, Margin = new Thickness(0, 0, 0, 16), VerticalAlignment = VerticalAlignment.Top, ToolTip = "More" };
        AutomationProperties.SetName(more, "More");
        more.Click += (_, _) => OpenMenu(more);
        DockPanel.SetDock(more, Dock.Right);
        var top = new DockPanel { Children = { more, bar } };

        AutomationProperties.SetName(_search, "Search flags");
        var hint = Ui.Muted("Search", 14);
        hint.Margin = new Thickness(37, 0, 0, 0);
        hint.VerticalAlignment = VerticalAlignment.Center;
        hint.IsHitTestVisible = false;
        var glass = Icon("\uE721");
        glass.Margin = new Thickness(12, 0, 0, 0);
        glass.HorizontalAlignment = HorizontalAlignment.Left;
        glass.IsHitTestVisible = false;
        _search.TextChanged += (_, _) => { hint.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Refresh(); };
        var search = new Grid { Margin = new Thickness(0, 0, 0, 16), Children = { _search, hint, glass } };

        _emptyTitle.TextAlignment = _emptyText.TextAlignment = TextAlignment.Center;
        _emptyText.Margin = new Thickness(0, 4, 0, 0);
        _empty = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 380, Margin = new Thickness(0, 32, 0, 0), IsHitTestVisible = false, Children = { _emptyTitle, _emptyText } };
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(search, Dock.Top);
        Content = new DockPanel { Children = { top, search, new Grid { Children = { _grid, _empty } } } };
        Reload();
    }

    private void AllowDelete()
    {
        var any = _delete.IsEnabled = _grid.SelectedItems.Count > 0;
        ((UIElement)_delete.Content).Opacity = any ? 1 : 0.45; // icon and word don't take the button's own disabled colour
        if (any && !SystemParameters.HighContrast) _delete.Foreground = Look.Solid(0xFFFFFF);
        else _delete.ClearValue(ForegroundProperty);
    }

    private static Button Tool(string glyph, string text, Action click)
    {
        var b = new Button { Content = Ui.Across(Icon(glyph), new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center }) };
        AutomationProperties.SetName(b, text);
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Without a colour of its own, so it follows the button it is in.</summary>
    private static TextBlock Icon(string glyph) =>
        new() { Text = glyph, FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 14, VerticalAlignment = VerticalAlignment.Center };

    /// <summary>The name with a small mark after it when the flag needs Fleasion.</summary>
    private class NameColumn : DataGridTextColumn
    {
        protected override FrameworkElement GenerateElement(DataGridCell cell, object item)
        {
            var text = base.GenerateElement(cell, item);
            text.VerticalAlignment = VerticalAlignment.Center;
            if (item is not FlagRow { NeedsFleasion: true }) return text;
            var mark = Ui.Glyph("\uE8AB", 11);
            mark.SetResourceReference(TextBlock.ForegroundProperty, "SystemFillColorCautionBrush");
            mark.Background = System.Windows.Media.Brushes.Transparent; // the whole mark shows the tooltip, not only its lines
            mark.ToolTip = "This flag is not on Roblox's own list, so it only works while Fleasion is on.";
            AutomationProperties.SetName(mark, "Needs Fleasion");
            return Ui.Across(text, mark);
        }
    }

    /// <summary>Finishes an open edit. One that isn't valid goes back to the old text.</summary>
    public void Commit()
    {
        if (!_grid.CommitEdit(DataGridEditingUnit.Row, true)) _grid.CancelEdit(DataGridEditingUnit.Row);
    }

    public void Reload()
    {
        Commit();
        var selected = _grid.SelectedItems.OfType<FlagRow>().Select(r => r.Name).ToHashSet();
        _rows.Clear();
        foreach (var (k, v) in _settings.FastFlags) _rows.Add(new FlagRow { Name = k, Value = Flags.Text(v), Preset = EnginePresets.Sets(_settings.FastFlags, k) });
        foreach (var r in _view.OfType<FlagRow>().Where(r => selected.Contains(r.Name)).ToList()) _grid.SelectedItems.Add(r);
        ShowEmpty();
    }

    private void Refresh()
    {
        Commit(); // the table can't refresh while a row is being edited
        _view.Refresh();
        ShowEmpty();
    }

    private void ShowEmpty()
    {
        _empty.Visibility = _view.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        if (!_view.IsEmpty) return;
        var presets = _rows.Count(r => r.Preset);
        (_emptyTitle.Text, _emptyText.Text) =
            _rows.Count == 0 ? ("No Fast Flags yet", "Press \"Add new\" to add one or to import a list.")
            : _search.Text.Trim().Length > 0 || _rows.Count > presets || _presets.IsChecked == true ? ("Nothing found", "No flag matches the search and the filters.")
            : ("No flags of your own", $"{(presets == 1 ? "One flag comes" : $"{presets} flags come")} from the settings on other pages. Turn on \"Show preset flags\" to see {(presets == 1 ? "it" : "them")}.");
    }

    /// <summary>Remembers the current flags so any change can be undone.</summary>
    public void Remember() => _history.Push(_settings.FastFlags.ToJsonString());

    private void Undo()
    {
        if (!_history.TryPop(out var json)) return;
        _settings.FastFlags = JsonNode.Parse(json)!.AsObject();
        Done();
    }

    private void Done() { Reload(); _changed(); }

    private void CellEdited(object? sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit || e.Row.Item is not FlagRow row || e.EditingElement is not TextBox box) return;
        var text = box.Text.Trim();
        var renamed = e.Column is NameColumn;
        var before = renamed ? row.Name : row.Value;
        if (text == before) return;
        var problem = !renamed ? Flags.Problem(row.Name, text)
            : _settings.FastFlags.ContainsKey(text) ? "There is already a flag with this name." : Flags.Problem(text, row.Value);
        if (problem is not null)
        {
            e.Cancel = true;
            box.Text = before;
            Ui.Warn(problem);
            return;
        }
        Remember();
        var old = _settings.FastFlags[row.Name];
        if (renamed)
        {
            _settings.FastFlags.Remove(row.Name);
            _settings.FastFlags[text] = old;
        }
        else _settings.FastFlags[row.Name] = Flags.Retype(old, text);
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

    /// <summary>Asks first, then removes every flag.</summary>
    public void ResetAll()
    {
        if (_settings.FastFlags.Count == 0) { MessageBox.Show("No Fast Flags are set.", "Blimpstrap"); return; }
        if (!Ui.Confirm($"Remove all {_settings.FastFlags.Count} Fast Flags? That includes the old menus on the Mods page and flags you added yourself.\n\nYou can undo this in the Fast Flag Editor, under More.")) return;
        Remember();
        _settings.FastFlags.Clear();
        Done();
    }

    private void OpenMenu(Button from)
    {
        static MenuItem Item(string text, Action? click = null, bool enabled = true)
        {
            var i = new MenuItem { Header = text, IsEnabled = enabled };
            if (click is not null) i.Click += (_, _) => click();
            return i;
        }
        var filter = Item("Only flags that need Fleasion", () => { _fleasionOnly = !_fleasionOnly; Refresh(); });
        filter.IsChecked = _fleasionOnly;
        var any = _settings.FastFlags.Count > 0;
        var menu = new ContextMenu
        {
            PlacementTarget = from, Placement = PlacementMode.Bottom,
            Items = { Item("Undo", Undo, _history.Count > 0), Item("Copy all as JSON", Copy, any), filter, new Separator() },
        };
        foreach (var p in _settings.FlagProfiles.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
        {
            var one = Item("Profile: " + p.Name.Replace("_", "__")); // a single _ would become a shortcut key
            one.Items.Add(Item("Load", () => LoadProfile(p)));
            one.Items.Add(Item("Replace with the current flags", () => SaveProfile(p.Name), any));
            one.Items.Add(Item("Delete", () => { if (Ui.Confirm($"Delete the profile \"{p.Name}\"? The flags in the table stay as they are.")) _settings.FlagProfiles.Remove(p); }));
            menu.Items.Add(one);
        }
        menu.Items.Add(Item("Save as a profile...", NewProfile, any));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("What the small mark means", () => MessageBox.Show("Roblox only reads flags that are on its own list. Flags with the two arrows are not on it. Fleasion passes them on, so they do nothing while Fleasion is off.", "Blimpstrap")));
        menu.Items.Add(Item("Reset all flags", ResetAll, any));
        menu.IsOpen = true;
    }

    private void LoadProfile(FlagProfile p) => Ui.Try(() =>
    {
        var flags = new JsonObject();
        FlagImport.Read(p.Flags, flags).ApplyTo(flags);
        Remember();
        _settings.FastFlags = flags;
        Done();
    });

    private void NewProfile()
    {
        var name = new TextBox { Width = 340 };
        AutomationProperties.SetName(name, "Profile name");
        if (Dialogs.Ask(this, "Save as a profile", "Save", Ui.Text("Name"), name) && name.Text.Trim().Length > 0) SaveProfile(name.Text.Trim());
    }

    private void SaveProfile(string name)
    {
        Commit();
        var flags = _settings.FastFlags.ToJsonString();
        if (_settings.FlagProfiles.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is not { } p)
            _settings.FlagProfiles.Add(new FlagProfile { Name = name, Flags = flags });
        else if (p.Flags != flags && Ui.Confirm($"Replace the profile \"{p.Name}\" with the current flags?")) p.Flags = flags;
    }

    private void Add()
    {
        var dialog = new AddFlagDialog { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() != true) return;
        if (dialog.Json is { } json) { Import(json); return; }
        var (name, value) = (dialog.FlagName, dialog.FlagValue);
        if (_settings.FastFlags[name] is { } old && Flags.Text(old) != value && !Ui.Confirm($"{name} is already set to {Flags.Text(old)}. Change it to {value}?")) return;
        Remember();
        _settings.FastFlags[name] = value;
        _fleasionOnly = false;
        if (EnginePresets.Sets(_settings.FastFlags, name)) _presets.IsChecked = true;
        _search.Text = "";
        Done();
        _view.Refresh();
        _grid.SelectedItem = _rows.First(r => r.Name == name);
        _grid.ScrollIntoView(_grid.SelectedItem);
    }

    private void Import(string text)
    {
        FlagImport import;
        try { import = FlagImport.Read(text, _settings.FastFlags); }
        catch (FormatException ex) { Ui.Warn(ex.Message + "\n\nNothing was changed."); return; }

        if (import.Added.Count + import.Changed.Count == 0)
        {
            MessageBox.Show(import.Same.Count > 0 ? "You already have all of these flags." : "There are no flags in this text.", "Blimpstrap");
            return;
        }

        var lines = new List<string>();
        lines.AddRange(import.Added.Select(a => $"+ {a.Key} = {Flags.Text(a.Value)}{Note(a.Key)}"));
        lines.AddRange(import.Changed.Select(c => $"~ {c.Key}: {c.Value.Old} → {Flags.Text(c.Value.New)}{Note(c.Key)}"));
        var summary = new List<string> { $"{import.Added.Count} new", $"{import.Changed.Count} changed", $"{import.Same.Count} already set" };
        if (import.Duplicates.Count > 0) summary.Add($"{import.Duplicates.Count} listed twice (the last value is used)");
        if (import.Skipped.Count > 0) summary.Add($"{import.Skipped.Count} skipped (not a simple value)");

        var list = new TextBox { Text = string.Join('\n', lines), IsReadOnly = true, Height = 280, Width = 640, VerticalContentAlignment = VerticalAlignment.Top, FontFamily = new("Consolas"), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
        AutomationProperties.SetName(list, "Changes");
        var note = Ui.Muted(import.Ignored > 0 ? $"{import.Ignored} of these are not on Roblox's own list, so they only work while Fleasion is on." : "");
        if (!Dialogs.Ask(this, "Import Fast Flags", "Import", Ui.Text(string.Join(", ", summary)), list, note)) return;
        Remember();
        import.ApplyTo(_settings.FastFlags);
        _search.Text = "";
        Done();

        static string Note(string name) => FlagCatalog.Status(name) == FlagStatus.Ignored ? "   (needs Fleasion)" : "";
    }

    private void Copy() => Ui.Try(() => { Commit(); Clipboard.SetText(Flags.Export(_settings.FastFlags)); });

    private void Export()
    {
        Commit();
        var dlg = new SaveFileDialog { Title = "Export Fast Flags", Filter = "JSON (*.json)|*.json", FileName = "FastFlags.json" };
        if (dlg.ShowDialog() == true) Ui.Try(() => File.WriteAllText(dlg.FileName, Flags.Export(_settings.FastFlags)));
    }
}

/// <summary>One flag by hand, or many from JSON. Laid out like Bloxstrap's AddFastFlagDialog.xaml (MIT, see <see cref="FlagEditor"/>).</summary>
public class AddFlagDialog : Window
{
    private readonly TextBox _name = new() { Margin = new Thickness(0, 0, 0, 12) }, _value = new();
    private readonly TextBox _json = new()
    {
        Margin = new Thickness(0, 0, 0, 10), AcceptsTab = true, AcceptsReturn = true, Height = 170, VerticalContentAlignment = VerticalAlignment.Top,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new("Consolas"),
    };
    private readonly TabControl _tabs = new() { Margin = new Thickness(16) };

    public string FlagName => _name.Text.Trim();
    public string FlagValue => _value.Text.Trim();
    /// <summary>The text to import, or null when a single flag was added.</summary>
    public string? Json => _tabs.SelectedIndex == 1 ? _json.Text : null;

    public AddFlagDialog()
    {
        Title = "Add Fast Flag";
        Width = 480;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        AutomationProperties.SetName(_name, "Name");
        AutomationProperties.SetName(_value, "Value");
        AutomationProperties.SetName(_json, "JSON");
        var single = new Grid
        {
            Margin = new Thickness(16), ColumnDefinitions = { new() { Width = new GridLength(100) }, new() },
            RowDefinitions = { new() { Height = GridLength.Auto }, new() { Height = GridLength.Auto } },
        };
        void Put(FrameworkElement e, int row, int column) { Grid.SetRow(e, row); Grid.SetColumn(e, column); single.Children.Add(e); }
        var (nameLabel, valueLabel) = (Ui.Text("Name"), Ui.Text("Value"));
        nameLabel.VerticalAlignment = valueLabel.VerticalAlignment = VerticalAlignment.Center;
        nameLabel.Margin = new Thickness(0, 0, 0, 12);
        Put(nameLabel, 0, 0); Put(_name, 0, 1); Put(valueLabel, 1, 0); Put(_value, 1, 1);

        var example = Ui.Muted("{\n    \"FFlagDebugSkyGray\": \"True\"\n}", 14);
        example.FontFamily = _json.FontFamily;
        example.Margin = new Thickness(12, 8, 0, 0);
        example.IsHitTestVisible = false;
        _json.TextChanged += (_, _) => example.Visibility = _json.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var import = new StackPanel { Margin = new Thickness(16), Children = { new Grid { Children = { _json, example } } } };
        void Source(string text, Action click)
        {
            var b = Ui.Button(text, click);
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.Margin = new Thickness(0, import.Children.Count > 1 ? 6 : 0, 0, 0);
            import.Children.Add(b);
        }
        Source("Import from file", () =>
        {
            var dlg = new OpenFileDialog { Title = "Import Fast Flags", Filter = "Fast Flags (*.json;*.txt)|*.json;*.txt|All files|*.*" };
            if (dlg.ShowDialog(this) == true) ReadFile(dlg.FileName);
        });
        foreach (var (name, file) in OtherLaunchers.Find()) Source($"Import from {name}", () => ReadFile(file));

        _tabs.Items.Add(new TabItem { Header = "Add single", Content = single });
        _tabs.Items.Add(new TabItem { Header = "Import JSON", Content = import });

        var ok = Ui.Button("OK", Accept, accent: true);
        ok.IsDefault = true;
        ok.IsEnabled = false;
        var cancel = new Button { Content = "Cancel", IsCancel = true };
        ok.MinWidth = cancel.MinWidth = 100;
        void Check() => ok.IsEnabled = _tabs.SelectedIndex == 1 ? _json.Text.Trim().Length > 0 : FlagName.Length > 0;
        _tabs.SelectionChanged += (_, _) => Check();
        _json.TextChanged += (_, _) => Check();
        _name.TextChanged += (_, _) =>
        {
            Check();
            if (FlagName is not ['{' or '"', ..]) return;
            _json.Text = _name.Text; // a whole list, pasted here by habit
            _name.Text = "";
            _tabs.SelectedIndex = 1;
        };
        _name.AcceptsReturn = true; // or only the first line of such a list would arrive
        _name.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; if (ok.IsEnabled) Accept(); } };
        _name.MaxLines = 1;

        var buttons = Ui.Across(ok, cancel);
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        var foot = new Border { Padding = new Thickness(15), Child = buttons };
        foot.SetResourceReference(Border.BackgroundProperty, "SolidBackgroundFillColorSecondaryBrush");
        Content = new StackPanel { Children = { _tabs, foot } };
        Loaded += (_, _) => _name.Focus();
    }

    /// <summary>Stays open when something is wrong, so nothing has to be typed again.</summary>
    private void Accept()
    {
        string? problem = null;
        if (Json is null) problem = Flags.Problem(FlagName, FlagValue);
        else try { FlagImport.Read(Json, new JsonObject()); } catch (FormatException ex) { problem = ex.Message; }
        if (problem is null) DialogResult = true;
        else Ui.Warn(problem);
    }

    private void ReadFile(string file)
    {
        try
        {
            if (new FileInfo(file).Length > 5_000_000) { Ui.Warn("That file is too large to be a list of Fast Flags."); return; }
            _json.Text = File.ReadAllText(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Ui.Warn($"The file could not be read:\n\n{ex.Message}"); }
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
