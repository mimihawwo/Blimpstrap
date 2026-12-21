using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

/// <summary>A sample of the chosen font, the fonts on this PC, and a button for any other file.</summary>
public class FontPicker : StackPanel
{
    private static readonly InstalledFont None = new("Roblox's own font", "");
    private static readonly DataTemplate Item = (DataTemplate)XamlReader.Parse("""
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
          <TextBlock Text="{Binding Name}" FontFamily="{Binding Family}" FontSize="15" TextTrimming="CharacterEllipsis" />
        </DataTemplate>
        """);
    private static readonly ItemsPanelTemplate OnlyVisible = (ItemsPanelTemplate)XamlReader.Parse(
        """<ItemsPanelTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><VirtualizingStackPanel /></ItemsPanelTemplate>""");

    private readonly ModSettings _mods;
    private readonly TextBlock _sample = new() { Text = "Aa Bb Cc 123   The quick brown fox.", FontSize = 20, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly ComboBox _list = new() { Width = 258, MaxDropDownHeight = 420, ItemTemplate = Item, ItemsPanel = OnlyVisible };
    private List<InstalledFont>? _fonts;
    private bool _filling;

    public FontPicker(ModSettings mods)
    {
        _mods = mods;
        _sample.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
        var box = new Border { Child = _sample, Padding = new Thickness(14, 9, 14, 11), CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 8), Width = 380 };
        box.SetResourceReference(Border.BackgroundProperty, "NavHoverBrush");
        AutomationProperties.SetName(_list, "Installed fonts");
        _list.SelectionChanged += (_, _) => { if (!_filling && _list.SelectedItem is InstalledFont f) Use(f.File.Length == 0 ? null : f.File); };
        var custom = Ui.Button("Custom font", ChooseFile);
        custom.Width = 114;
        Children.Add(box);
        Children.Add(Ui.Across(_list, custom));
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
        FontFamily? family = null;
        if (_mods.Presets.GetValueOrDefault(ModPresets.Font) is { } current)
        {
            var file = Path.Combine(Paths.PresetFiles, current);
            var known = _fonts?.FirstOrDefault(f => Path.GetFileName(f.File).Equals(ModPresets.DisplayName(current), StringComparison.OrdinalIgnoreCase));
            if (known is null) items.Add(known = new(ModPresets.DisplayName(current) + (File.Exists(file) ? "" : " (missing)"), file));
            chosen = known;
            family = File.Exists(file) ? InstalledFonts.FromFile(file) : null;
        }
        if (_fonts is not null) items.AddRange(_fonts);
        _list.ItemsSource = items;
        _list.SelectedItem = chosen;
        if (family is null) _sample.ClearValue(TextBlock.FontFamilyProperty); else _sample.FontFamily = family;
        _filling = false;
    }

    private void Use(string? file)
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
