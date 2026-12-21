using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;

namespace Mimistrap.Views;

/// <summary>Blimpstrap's own title bar instead of the coloured one from Windows. Snapping, shadows, round corners and the Windows 11 layouts keep working.</summary>
public static class Chrome
{
    public const double Height = 40;

    private static readonly Style ButtonStyle = (Style)XamlReader.Parse("""
        <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Button">
          <Setter Property="Focusable" Value="False"/>
          <Setter Property="Width" Value="46"/>
          <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
            <Border Background="{TemplateBinding Background}">
              <TextBlock Text="{TemplateBinding Content}" FontFamily="Segoe Fluent Icons, Segoe MDL2 Assets" FontSize="10" HorizontalAlignment="Center" VerticalAlignment="Center" Foreground="{TemplateBinding Foreground}"/>
            </Border>
          </ControlTemplate></Setter.Value></Setter>
        </Style>
        """);

    /// <summary>Takes the frame off and puts the buttons on top of what the window shows. Call it once the content is there.</summary>
    /// <param name="light">White buttons whatever the theme is, for windows with a dark scene.</param>
    public static void Attach(Window window, bool light = false)
    {
        WindowChrome.SetWindowChrome(window, new WindowChrome
        {
            CaptionHeight = Height, CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0, 0, 0, 1), UseAeroCaptionButtons = false,
            ResizeBorderThickness = window.ResizeMode is ResizeMode.CanResize or ResizeMode.CanResizeWithGrip ? new Thickness(6) : new Thickness(0),
        });
        var content = (UIElement)window.Content;
        window.Content = null;
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Height = 34 };
        Panel.SetZIndex(bar, 50);
        Button? size = null;
        if (window.ResizeMode != ResizeMode.NoResize) Add("\uE921", "Minimize", () => window.WindowState = WindowState.Minimized);
        if (window.ResizeMode is ResizeMode.CanResize or ResizeMode.CanResizeWithGrip)
            size = Add("\uE922", "Maximize", () => window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
        Add("\uE8BB", "Close", window.Close);
        var whole = new Grid { Children = { content, bar } };
        window.Content = whole;

        void Sized()
        {
            bool max = window.WindowState == WindowState.Maximized;
            if (size is not null) { size.Content = max ? "\uE923" : "\uE922"; AutomationProperties.SetName(size, max ? "Restore" : "Maximize"); }
            whole.Margin = max ? Overhang(window) : new Thickness();
        }
        window.StateChanged += (_, _) => Sized();
        window.SourceInitialized += (_, _) =>
        {
            var source = (HwndSource)PresentationSource.FromVisual(window);
            if (size is not null) source.AddHook(new SizeButton(window, size, Paint).Hook);
            int round = 2, none = unchecked((int)0xFFFFFFFE);
            DwmSetWindowAttribute(source.Handle, 33, ref round, 4); // Windows 11 only. Windows 10 says no, which is fine
            DwmSetWindowAttribute(source.Handle, 34, ref none, 4);  // no line in the accent colour of Windows
            Sized();
            if (window.SizeToContent != SizeToContent.Manual) window.InvalidateMeasure(); // WPF measured it with the old frame
        };

        Button Add(string glyph, string name, Action click)
        {
            var b = new Button { Content = glyph, Style = ButtonStyle };
            AutomationProperties.SetName(b, name);
            WindowChrome.SetIsHitTestVisibleInChrome(b, true);
            Paint(b, false);
            b.MouseEnter += (_, _) => Paint(b, true);
            b.MouseLeave += (_, _) => Paint(b, false);
            b.Click += (_, _) => click();
            bar.Children.Add(b);
            return b;
        }
        void Paint(Button b, bool over)
        {
            bool close = AutomationProperties.GetName(b) == "Close";
            if (over && close) b.Background = Look.Solid(0xC42B1C);
            else if (!over) b.Background = Brushes.Transparent;
            else if (light) b.Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255));
            else b.SetResourceReference(Control.BackgroundProperty, "NavHoverBrush");
            if (light || over && close) b.Foreground = Brushes.White; else b.SetResourceReference(Control.ForegroundProperty, "TextFillColorPrimaryBrush");
        }
    }

    /// <summary>What Windows finds at a few places of the window. For the screenshot tool.</summary>
    public static string Report(Window w)
    {
        var h = new WindowInteropHelper(w).Handle;
        double s = VisualTreeHelper.GetDpi(w).DpiScaleX;
        nint At(double x, double y)
        {
            var p = w.PointToScreen(new Point(x, y));
            return SendMessage(h, 0x0084, 0, (nint)(((int)p.Y & 0xFFFF) << 16 | (int)p.X & 0xFFFF));
        }
        var content = (FrameworkElement)w.Content;
        return $"{w.Title}: window {w.ActualWidth}x{w.ActualHeight}, content {content.ActualWidth}x{content.ActualHeight}, scale {s}; title {At(300, 20)}, close {At(content.ActualWidth - 20, 15)}, size {At(content.ActualWidth - 66, 15)}, small {At(content.ActualWidth - 112, 15)}, left edge {At(1, 300)}, inside {At(300, 300)}\n";
    }

    /// <summary>A maximized window is a little larger than the screen, by the frame it would normally have.</summary>
    private static Thickness Overhang(Window window)
    {
        var dpi = VisualTreeHelper.GetDpi(window);
        uint d = (uint)dpi.PixelsPerInchX;
        double x = (GetSystemMetricsForDpi(32, d) + GetSystemMetricsForDpi(92, d)) / dpi.DpiScaleX, y = (GetSystemMetricsForDpi(33, d) + GetSystemMetricsForDpi(92, d)) / dpi.DpiScaleY;
        return new Thickness(x, y, x, y);
    }

    /// <summary>Tells Windows where the maximize button is, so pointing at it shows the snap layouts. Windows then keeps the mouse to itself, so the button is drawn and clicked from here.</summary>
    private sealed class SizeButton(Window window, Button button, Action<Button, bool> paint)
    {
        private const int Here = 9; // HTMAXBUTTON
        private bool _over, _down;

        public nint Hook(nint hwnd, int message, nint w, nint l, ref bool handled)
        {
            switch (message)
            {
                case 0x0084: // WM_NCHITTEST
                    bool over = false;
                    try
                    {
                        var p = button.PointFromScreen(new Point((short)(l & 0xFFFF), (short)(l >> 16 & 0xFFFF)));
                        over = p.X >= 0 && p.Y >= (window.WindowState == WindowState.Maximized ? 0 : 5) && p.X < button.ActualWidth && p.Y < button.ActualHeight;
                    }
                    catch (InvalidOperationException) { } // not on the screen yet
                    Over(over);
                    if (!over) return 0;
                    handled = true;
                    return Here;
                case 0x02A2 or 0x02A3: Over(false); _down = false; break; // the mouse left
                case 0x00A1 when w == Here: _down = handled = true; break; // pressed
                case 0x00A2 when w == Here: // let go
                    handled = true;
                    if (_down) window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                    _down = false;
                    break;
            }
            return 0;
        }

        private void Over(bool over)
        {
            if (over == _over) return;
            paint(button, _over = over);
        }
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")] private static extern nint SendMessage(nint h, int message, nint w, nint l);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint h, int what, ref int value, int size);
    [DllImport("user32.dll")] private static extern int GetSystemMetricsForDpi(int what, uint dpi);
}

/// <summary>
/// The outline around the control in use. It only shows while someone moves around with Tab or the arrow keys.
/// WPF itself also shows it after Alt, so on every Alt+Tab.
/// </summary>
public sealed class FocusOutline : INotifyPropertyChanged
{
    public static FocusOutline Current { get; } = new();
    public event PropertyChangedEventHandler? PropertyChanged;

    private bool _shown;
    public bool Shown
    {
        get => _shown;
        private set { if (_shown == value) return; _shown = value; PropertyChanged?.Invoke(this, new(nameof(Shown))); }
    }

    private static readonly Style Outline = Make();

    private static Style Make()
    {
        var box = new FrameworkElementFactory(typeof(Rectangle));
        box.SetValue(Shape.StrokeThicknessProperty, 2.0);
        box.SetValue(FrameworkElement.MarginProperty, new Thickness(-2));
        box.SetValue(Rectangle.RadiusXProperty, 6.0);
        box.SetValue(Rectangle.RadiusYProperty, 6.0);
        box.SetResourceReference(Shape.StrokeProperty, "TextFillColorPrimaryBrush");
        box.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(Shown)) { Source = Current, Converter = new BooleanToVisibilityConverter() });
        var style = new Style { Setters = { new Setter(Control.TemplateProperty, new ControlTemplate { VisualTree = box }) } };
        style.Seal();
        return style;
    }

    public static void Use()
    {
        InputManager.Current.PreProcessInput += (_, e) => Current.See(e.StagingItem.Input);
        // whatever outline a control came with, it gets ours right before it is used
        EventManager.RegisterClassHandler(typeof(FrameworkElement), Keyboard.PreviewGotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, e) =>
        {
            if (e.NewFocus is not FrameworkElement f || f.FocusVisualStyle is null || f.FocusVisualStyle == Outline) return;
            f.FocusVisualStyle = f is ScrollViewer ? null : Outline; // around a whole page it only confuses
        }));
    }

    private void See(InputEventArgs input)
    {
        if (input is KeyEventArgs { RoutedEvent: var what } key && what == Keyboard.PreviewKeyDownEvent) See(key.Key);
        else if (input is MouseButtonEventArgs) Shown = false;
    }

    public void See(Key key)
    {
        if (key is Key.System or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin) Shown = false;
        else if (key is Key.Tab or Key.Left or Key.Right or Key.Up or Key.Down) Shown = true;
    }
}
