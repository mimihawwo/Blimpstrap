using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Markup;
using Microsoft.Win32;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

/// <summary>The fonts on this PC, a button for any other file, and a line of text in the chosen font.</summary>
public class FontPicker : StackPanel
{
    private static readonly InstalledFont None = new("Roblox's own", "");
    private static readonly DataTemplate Item = (DataTemplate)XamlReader.Parse("""
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
          <TextBlock Text="{Binding Name}" FontFamily="{Binding Family}" FontSize="14" TextTrimming="CharacterEllipsis" />
        </DataTemplate>
        """);
    private static readonly ItemsPanelTemplate OnlyVisible = (ItemsPanelTemplate)XamlReader.Parse(
        """<ItemsPanelTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><VirtualizingStackPanel /></ItemsPanelTemplate>""");

    private readonly ModSettings _mods;
    private readonly ComboBox _list = new() { Width = 190, MaxDropDownHeight = 420, ItemTemplate = Item, ItemsPanel = OnlyVisible };
    private List<InstalledFont>? _fonts;
    private bool _filling;

    public TextBlock Sample { get; } = new() { FontSize = 16, Width = 308, Margin = new Thickness(2, 8, 2, 0), TextTrimming = TextTrimming.CharacterEllipsis };

    public FontPicker(ModSettings mods)
    {
        _mods = mods;
        Sample.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
        AutomationProperties.SetName(_list, "Installed fonts");
        _list.SelectionChanged += (_, _) => { if (!_filling && _list.SelectedItem is InstalledFont f) Use(f.File.Length == 0 ? null : f.File); };
        var custom = Ui.Button("Custom font", ChooseFile);
        custom.Width = 114;
        Children.Add(Ui.Across(_list, custom));
        Children.Add(Sample);
        Fill();
    }

    public async void Refresh()
    {
        Fill();
        if (_fonts is not null) return;
        _fonts = await InstalledFonts.GetAsync();
        Fill();
    }

    private void Fill()
    {
        _filling = true;
        var items = new List<InstalledFont> { None };
        var chosen = None;
        if (_mods.Presets.GetValueOrDefault(ModPresets.Font) is { } current)
        {
            var file = Path.Combine(Paths.PresetFiles, current);
            bool exists = File.Exists(file);
            var family = exists ? InstalledFonts.FromFile(file) : null;
            var known = _fonts?.FirstOrDefault(f => Path.GetFileName(f.File).Equals(ModPresets.DisplayName(current), StringComparison.OrdinalIgnoreCase));
            if (known is null) items.Add(known = new(ModPresets.DisplayName(current) + (exists ? "" : " (missing)"), file, family));
            chosen = known;
            Sample.Text = !exists ? "The file is gone. Roblox's own font is used." : family is null ? "There is no preview for this font." : "The quick brown fox 123";
            if (family is null) Sample.ClearValue(TextBlock.FontFamilyProperty); else Sample.FontFamily = family;
        }
        Sample.Visibility = chosen == None ? Visibility.Collapsed : Visibility.Visible;
        if (_fonts is not null) items.AddRange(_fonts);
        _list.ItemsSource = items;
        _list.SelectedItem = chosen;
        _filling = false;
    }

    /// <param name="file">Null for Roblox's own font.</param>
    public void Use(string? file)
    {
        Ui.Try(() => ModPresets.Set(_mods, ModPresets.Font, file is null ? null : ModPresets.AddFile(ModPresets.Font, file)));
        Fill();
    }

    private void ChooseFile()
    {
        var dlg = new OpenFileDialog { Title = "Choose a font", Filter = "Fonts (*.ttf;*.otf)|*.ttf;*.otf" };
        if (dlg.ShowDialog() == true) Use(dlg.FileName);
    }
}
