using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

/// <summary>One choice in a <see cref="PreviewPicker"/>. The picture is 16:9 and loaded when it is first shown. Without one only the name shows.</summary>
public class PreviewChoice(string? value, string label, Func<ImageSource?>? picture = null)
{
    public string? Value { get; } = value;
    public string Label { get; } = label;
    public ImageSource? Picture => _picture.Value;

    private readonly Lazy<ImageSource?> _picture = new(() =>
    {
        try { return picture?.Invoke(); }
        catch (Exception ex) { Logger.Write(ex, $"No preview for {label}"); return null; }
    });
}

/// <summary>A button that shows the current choice with a small picture. It opens all choices as tiles, with a large picture of the one pointed at.</summary>
public class PreviewPicker : Button
{
    private const double Inside = 480, Gap = 8;
    /// <summary>The look of one tile, for a list item or a radio button.</summary>
    internal static Style TileStyle(string control, string chosen) => (Style)XamlReader.Parse($$"""
        <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="{{control}}">
          <Setter Property="FocusVisualStyle" Value="{DynamicResource DefaultControlFocusVisualStyle}"/>
          <Setter Property="Cursor" Value="Hand"/>
          <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="{{control}}">
            <Border x:Name="Edge" CornerRadius="9" BorderThickness="2" Padding="4" Background="Transparent" BorderBrush="{DynamicResource CardStrokeColorDefaultBrush}">
              <ContentPresenter/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Edge" Property="Background" Value="{DynamicResource NavHoverBrush}"/></Trigger>
              <Trigger Property="{{chosen}}" Value="True"><Setter TargetName="Edge" Property="BorderBrush" Value="{DynamicResource AccentFillColorDefaultBrush}"/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate></Setter.Value></Setter>
        </Style>
        """);
    private static readonly Style Tile = TileStyle("ListBoxItem", "IsSelected");
    private static readonly ItemsPanelTemplate Wrap = (ItemsPanelTemplate)XamlReader.Parse(
        """<ItemsPanelTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"><WrapPanel /></ItemsPanelTemplate>""");

    /// <summary>Raised with the value of the tile the user picked, not when it was already the current one.</summary>
    public event Action<string?>? Chosen;

    private readonly Border _thumb = Frame(57, 5);
    private readonly TextBlock _label = Ui.Text("", 14);
    private readonly Popup _popup;
    private readonly Border _large = Frame(Inside, 8);
    private readonly TextBlock _largeName = Ui.Text("", 18, FontWeights.SemiBold);
    private IReadOnlyList<PreviewChoice> _choices = [];
    private string? _value;
    private long _closedAt;

    public string Label => _label.Text;
    public ListBox Tiles { get; } = new() { ItemsPanel = Wrap, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0) };
    /// <summary>What opens, for pictures of it.</summary>
    public FrameworkElement Card => (FrameworkElement)_popup.Child;

    /// <param name="browse">Adds a "Choose a file" button that runs this.</param>
    public PreviewPicker(string title, Action? browse = null)
    {
        SetResourceReference(StyleProperty, typeof(Button)); // a class of its own doesn't get the normal button look by itself
        Width = 240;
        MinHeight = 44;
        Padding = new Thickness(6, 5, 12, 5);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _label.TextWrapping = TextWrapping.NoWrap;
        _label.TextTrimming = TextTrimming.CharacterEllipsis;
        _label.VerticalAlignment = VerticalAlignment.Center;
        _label.Margin = new Thickness(9, 0, 8, 0);
        var arrow = Ui.Glyph("\uE70D", 10);
        DockPanel.SetDock(_thumb, Dock.Left);
        DockPanel.SetDock(arrow, Dock.Right);
        var face = new DockPanel { Children = { _thumb, arrow, _label } };
        Content = face;

        _largeName.HorizontalAlignment = HorizontalAlignment.Center;
        _largeName.VerticalAlignment = VerticalAlignment.Center;
        _largeName.TextTrimming = TextTrimming.CharacterEllipsis;
        _large.Child = _largeName;
        _large.Margin = new Thickness(0, 0, 0, 10);
        AutomationProperties.SetName(Tiles, title);
        KeyboardNavigation.SetDirectionalNavigation(Tiles, KeyboardNavigationMode.Contained);
        ScrollViewer.SetHorizontalScrollBarVisibility(Tiles, ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(Tiles, ScrollBarVisibility.Disabled);
        var body = new StackPanel { Width = Inside, Children = { _large, Tiles } };
        if (browse is null) Tiles.Margin = new Thickness(0, 0, 0, -Gap); // the last row has its gap too
        else
        {
            var button = Ui.Button("Choose a file", () => { Close(); browse(); });
            button.HorizontalAlignment = HorizontalAlignment.Left;
            button.Margin = new Thickness(0, 4, 0, 0);
            body.Children.Add(button);
        }
        var card = new Border { Child = body, Padding = new Thickness(12), CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1) };
        card.SetResourceReference(Border.BackgroundProperty, "ComboBoxDropDownBackground");
        card.SetResourceReference(Border.BorderBrushProperty, "ControlStrongStrokeColorDefaultBrush");
        _popup = new Popup { Child = card, PlacementTarget = this, Placement = PlacementMode.Bottom, VerticalOffset = 4, AllowsTransparency = true, StaysOpen = false };
        face.Children.Insert(0, _popup); // part of the page, so it follows a change between Light and Dark
        // that also makes this button a parent of the tiles, which should not press it
        card.MouseLeftButtonDown += (_, e) => e.Handled = true;
        card.MouseLeftButtonUp += (_, e) => e.Handled = true;

        _popup.Closed += (_, _) => _closedAt = Environment.TickCount64;
        card.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
            else if (e.Key is Key.Enter or Key.Space && Tiles.IsKeyboardFocusWithin) Pick(Tiles.SelectedIndex);
            else return;
            e.Handled = true;
        };
        Tiles.SelectionChanged += (_, _) => Enlarge(Tiles.SelectedIndex);
        Tiles.MouseLeave += (_, _) => Enlarge(Tiles.SelectedIndex);
        Click += (_, _) => { if (Environment.TickCount64 - _closedAt > 200) Open(); }; // the click that closed it should not open it again
    }

    internal static Border Frame(double width, double corner)
    {
        var b = new Border { Width = width, Height = Math.Round(width * 9 / 16), CornerRadius = new CornerRadius(corner) };
        RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.HighQuality);
        return b;
    }

    internal static void Paint(Border frame, ImageSource? picture)
    {
        // a background follows the round corners, an Image would not
        if (picture is null) frame.SetResourceReference(Border.BackgroundProperty, "NavHoverBrush");
        else frame.Background = new ImageBrush(picture) { Stretch = Stretch.UniformToFill };
    }

    /// <param name="value">Something that is not in the list shows as "Set by hand".</param>
    public void Show(IReadOnlyList<PreviewChoice> choices, string? value)
    {
        (_choices, _value) = (choices, value);
        var current = choices.FirstOrDefault(c => c.Value == value);
        _label.Text = current?.Label ?? "Set by hand";
        _thumb.Visibility = current?.Picture is null ? Visibility.Collapsed : Visibility.Visible;
        Paint(_thumb, current?.Picture);
        AutomationProperties.SetHelpText(this, _label.Text);
    }

    public void Open()
    {
        Fill();
        _popup.PopupAnimation = Look.Moves ? PopupAnimation.Fade : PopupAnimation.None;
        _popup.IsOpen = true;
        Dispatcher.BeginInvoke(() => (Tiles.Items[Math.Max(0, Tiles.SelectedIndex)] as ListBoxItem)?.Focus(), DispatcherPriority.Input);
    }

    /// <summary>What opens, laid out without opening it. For pictures of it.</summary>
    public FrameworkElement Laid()
    {
        Fill();
        Card.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Card.Arrange(new Rect(Card.DesiredSize));
        Card.UpdateLayout();
        return Card;
    }

    public void Close() { _popup.IsOpen = false; Focus(); }

    public void Pick(int index)
    {
        Close();
        if (index >= 0 && index < _choices.Count && _choices[index].Value != _value) Chosen?.Invoke(_choices[index].Value);
    }

    private void Fill()
    {
        bool pictures = _choices.Any(c => c.Picture is not null);
        _large.Visibility = pictures ? Visibility.Visible : Visibility.Collapsed;
        int across = _choices.Count switch { 1 => 2, <= 4 => _choices.Count, _ => 3 };
        double width = Math.Floor((Inside - (across - 1) * Gap) / across);
        Tiles.Items.Clear();
        for (int i = 0; i < _choices.Count; i++)
        {
            int index = i;
            var item = new ListBoxItem { Style = Tile, Content = Face(_choices[i], width - 12, pictures), Width = width, Margin = new Thickness(0, 0, (i + 1) % across == 0 ? 0 : Gap, Gap) };
            AutomationProperties.SetName(item, _choices[i].Label);
            item.MouseEnter += (_, _) => Enlarge(index);
            item.PreviewMouseLeftButtonUp += (_, e) => { e.Handled = true; Pick(index); };
            Tiles.Items.Add(item);
        }
        Tiles.SelectedIndex = _choices.ToList().FindIndex(c => c.Value == _value);
        Enlarge(Tiles.SelectedIndex);
    }

    private static FrameworkElement Face(PreviewChoice choice, double width, bool pictures)
    {
        var name = Ui.Text(choice.Label, 12.5);
        name.TextAlignment = TextAlignment.Center;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.TextWrapping = TextWrapping.NoWrap;
        name.VerticalAlignment = VerticalAlignment.Center;
        name.Margin = new Thickness(2, 6, 2, 4);
        if (choice.Picture is not { } picture) return new Grid { MinHeight = pictures ? Math.Round(width * 9 / 16) : 0, ToolTip = choice.Label, Children = { name } };
        var frame = Frame(width, 6);
        Paint(frame, picture);
        return new StackPanel { ToolTip = choice.Label, Children = { frame, name } };
    }

    private void Enlarge(int index)
    {
        var choice = index >= 0 && index < _choices.Count ? _choices[index] : null;
        Paint(_large, choice?.Picture);
        _largeName.Text = choice?.Picture is null ? choice?.Label ?? _label.Text : "";
    }
}

/// <summary>All choices next to each other as tiles that are always visible. For the one choice on a page that matters most.</summary>
public class PreviewTiles : UniformGrid
{
    private static readonly Style Tile = PreviewPicker.TileStyle("RadioButton", "IsChecked");

    /// <summary>Raised with the value of the tile the user picked, not when it was already the current one.</summary>
    public event Action<string?>? Chosen;
    public string? Value { get; private set; }

    public PreviewTiles(string title, IEnumerable<PreviewChoice> choices)
    {
        Margin = new Thickness(-3, 12, -3, 0);
        AutomationProperties.SetName(this, title);
        var group = Guid.NewGuid().ToString();
        foreach (var choice in choices)
        {
            var frame = PreviewPicker.Frame(100, 6);
            frame.Width = double.NaN;
            frame.SizeChanged += (_, e) => { if (e.WidthChanged) frame.Height = Math.Round(e.NewSize.Width * 9 / 16); };
            PreviewPicker.Paint(frame, choice.Picture);
            var name = Ui.Text(choice.Label, 13);
            (name.TextAlignment, name.TextTrimming, name.TextWrapping, name.Margin) = (TextAlignment.Center, TextTrimming.CharacterEllipsis, TextWrapping.NoWrap, new Thickness(0, 6, 0, 4));
            var tile = new RadioButton { Style = Tile, GroupName = group, Tag = choice.Value, Margin = new Thickness(3), Content = new StackPanel { Children = { frame, name } } };
            AutomationProperties.SetName(tile, choice.Label);
            tile.Click += (_, _) => { if (choice.Value != Value) { Value = choice.Value; Chosen?.Invoke(Value); } };
            Children.Add(tile);
        }
        Columns = Children.Count;
        SizeChanged += (_, e) => Columns = e.NewSize.Width < 110 * Children.Count ? 3 : Children.Count; // a narrow window gets two rows
    }

    /// <param name="value">Something that is not in the list marks no tile.</param>
    public void Show(string? value)
    {
        Value = value;
        foreach (RadioButton tile in Children) tile.IsChecked = Equals(tile.Tag, value);
    }
}

/// <summary>The 16:9 pictures for the pickers on the Mods page. Null means there is none.</summary>
public static class Pictures
{
    private const double Width = 320, Height = 180;

    /// <summary>A picture from Assets/Previews.</summary>
    public static ImageSource? Embedded(string name)
    {
        using var stream = typeof(Pictures).Assembly.GetManifestResourceStream($"Previews/{name}.png");
        return stream is null ? null : BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
    }

    /// <summary>The known cursors as drawings, because their real files are only about 20 pixels large.</summary>
    private static readonly Dictionary<string, (string Path, double Width, double Height, int Fill, int Edge, double Line, bool Shadow)> Drawn = new()
    {
        ["now"] = ("M 1,0.9 L 13.2,11.4 Q 14.2,12.6 12.7,12.8 L 8.6,12.9 L 10.8,18.4 Q 11.1,19.9 9.8,20.4 Q 8.5,20.8 7.8,19.4 L 5.6,14.4 L 2.4,17.3 Q 1,18.2 0.9,16.6 L 0.6,1.2 Q 0.6,0.5 1,0.9 Z", 14, 21, 0xFFFFFF, 0x141414, 1.15, true),
        ["2013"] = ("M 0.5,1.1 L 16.5,15.9 L 16.5,16.5 L 8.4,16.5 L 1.4,23.5 L 0.5,23.5 Z", 17, 24, 0x202020, 0xFFFFFF, 1, false),
        ["2006"] = ("M 6.9,7.2 L 41.2,19.2 L 29.8,27.2 L 62.9,58 L 55.2,63.2 L 25.9,30 L 14.3,37.5 Z", 71.7, 71.6, 0xFFFFFF, 0x000000, 0, false),
    };

    /// <summary>The outer edge of the 2006 cursor. Its outline is not equally thick everywhere, so a pen can't draw it.</summary>
    private const string Outline2006 = "M 0,0 L 51,19.2 L 38.2,28.7 L 71.7,58.2 L 53.4,71.6 L 26.5,37.2 L 12.7,46 Z";

    /// <summary>One of <see cref="Drawn"/>, sharp at every size.</summary>
    public static ImageSource KnownCursor(string id)
    {
        var c = Drawn[id];
        var shape = Geometry.Parse(c.Path);
        double scale = 108 / Math.Max(c.Width, c.Height);
        var pen = new Pen(Look.Solid(c.Edge), c.Line) { LineJoin = c.Shadow ? PenLineJoin.Round : PenLineJoin.Miter };
        return OnGrounds(c.Width * scale, c.Height * scale, dc =>
        {
            dc.PushTransform(new ScaleTransform(scale, scale));
            if (c.Shadow)
                for (int i = 1; i <= 12; i++)
                {
                    dc.PushTransform(new TranslateTransform(0, 1.1));
                    dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(9, 0, 0, 0)), i * 0.4) { LineJoin = PenLineJoin.Round }, shape);
                    dc.Pop();
                }
            if (id == "2006") dc.DrawGeometry(Look.Solid(c.Edge), null, Geometry.Parse(Outline2006));
            dc.DrawGeometry(Look.Solid(c.Fill), c.Line > 0 ? pen : null, shape);
            dc.Pop();
        });
    }

    private static ImageSource OnGrounds(double w, double h, Action<DrawingContext> cursor) => Draw(dc =>
    {
        dc.DrawRectangle(Look.Solid(0xE9E6EF), null, new Rect(0, 0, Width / 2, Height));
        dc.DrawRectangle(Look.Solid(0x3A3645), null, new Rect(Width / 2, 0, Width / 2, Height));
        foreach (var middle in new[] { Width / 4, Width * 3 / 4 })
        {
            dc.PushTransform(new TranslateTransform(middle - w / 2, (Height - h) / 2));
            cursor(dc);
            dc.Pop();
        }
    });

    /// <summary>A cursor file on a bright and on a dark ground.</summary>
    public static ImageSource? Cursor(byte[]? png)
    {
        if (png is null) return null;
        var picture = Trim(BitmapFrame.Create(new MemoryStream(png), BitmapCreateOptions.None, BitmapCacheOption.OnLoad));
        double scale = 108.0 / Math.Max(picture.PixelWidth, picture.PixelHeight);
        double w = picture.PixelWidth * scale, h = picture.PixelHeight * scale;
        return OnGrounds(w, h, dc => dc.DrawImage(picture, new Rect(0, 0, w, h)));
    }

    /// <summary>Cuts off the empty edges, which are most of a cursor file.</summary>
    public static BitmapSource Trim(BitmapSource picture)
    {
        picture = new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0);
        int w = picture.PixelWidth, h = picture.PixelHeight, left = w, top = h, right = -1, bottom = -1;
        var pixels = new byte[w * h * 4];
        picture.CopyPixels(pixels, w * 4, 0);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (pixels[(y * w + x) * 4 + 3] > 40)
                    (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
        return right < 0 ? picture : new CroppedBitmap(picture, new Int32Rect(left, top, right - left + 1, bottom - top + 1));
    }

    /// <summary>A few emoji from a font file.</summary>
    public static ImageSource? Emoji(string? file)
    {
        if (!File.Exists(file) || InstalledFonts.Emoji(file, 0x1F600, 0x1F44D, 0x1F525) is not { } emoji) return null;
        return Draw(dc =>
        {
            for (int i = 0; i < emoji.Count; i++)
            {
                var b = emoji[i].Bounds;
                double scale = 80 / Math.Max(b.Width, b.Height);
                dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, Width / 2 + (i - 1) * 98 - (b.X + b.Width / 2) * scale, Height / 2 - (b.Y + b.Height / 2) * scale));
                dc.DrawDrawing(emoji[i]);
                dc.Pop();
            }
        });
    }

    /// <summary>A sky file. It holds the picture in several sizes, so a smaller one is enough.</summary>
    public static ImageSource? Sky(string? file)
    {
        if (!File.Exists(file)) return null;
        using var stream = File.OpenRead(file);
        var sizes = BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames;
        return sizes.LastOrDefault(f => f.PixelWidth >= 512) ?? sizes[0];
    }

    private static ImageSource Draw(Action<DrawingContext> draw)
    {
        var group = new DrawingGroup();
        RenderOptions.SetBitmapScalingMode(group, BitmapScalingMode.HighQuality);
        using (var dc = group.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Width, Height)); // keeps the shape when the edges are empty
            draw(dc);
        }
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }
}
