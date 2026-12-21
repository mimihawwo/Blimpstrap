using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mimistrap.Core;

namespace Mimistrap.Loaders;

/// <summary>What a launch window needs to know. Built from settings, also from unsaved ones for previews.</summary>
public record LoaderOptions(string Title, ImageSource Icon, bool Spin, bool ShowBuild = false, string SkyColors = "dusk")
{
    public static LoaderOptions From(Settings s) =>
        new(string.IsNullOrWhiteSpace(s.LoaderTitle) ? "Roblox" : s.LoaderTitle, LoaderCatalog.Get(s.LoaderStyle).Shows(LoaderParts.Sky) ? IconLibrary.Load("mimistrap") : IconLibrary.Load(s.LoaderIcon, s.LoaderIconPath), s.LoaderSpin, s.LoaderShowBuild, s.SkyPalette);
}

/// <summary>
/// Base class for every launch window style. A style only draws: it never downloads,
/// saves or launches anything, so a preview has no side effects.
/// </summary>
public abstract class LoaderWindow : Window
{
    /// <summary>Raised by the Cancel control, the close button and Escape.</summary>
    public event Action? CancelRequested;

    protected LoaderWindow(LoaderOptions options)
    {
        Options = options;
        Title = options.Title;
        Icon = options.Icon;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = true;
        PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) RequestCancel(); };
        Closing += (_, e) =>
        {
            if (_closingByCode) return;
            e.Cancel = true; // the owner decides, then calls CloseLoader
            Dispatcher.BeginInvoke(RequestCancel);
        };
    }

    protected LoaderOptions Options { get; }
    private bool _closingByCode;

    public abstract void SetStatus(string text);

    /// <summary>0..1, or null when the amount is unknown (marquee).</summary>
    public abstract void SetProgress(double? value);

    /// <summary>The Roblox build being started, for example "production" and "0.751.0.7511602". Only drawn when turned on.</summary>
    public virtual void SetBuild(string channel, string version) { }

    /// <summary>Whether this style has a place for the game that is being joined.</summary>
    public virtual bool ShowsGame => false;

    /// <param name="icon">The square icon, if it could be loaded.</param>
    /// <param name="picture">The wide picture, if it could be loaded.</param>
    public virtual void SetGame(string name, string creator, ImageSource? icon, ImageSource? picture) { }

    protected void RequestCancel() => CancelRequested?.Invoke();

    public void CloseLoader()
    {
        _closingByCode = true;
        Close();
    }
}

public record LoaderStyle(string Id, string Name, string Era, LoaderParts Parts, Func<LoaderOptions, LoaderWindow> Create)
{
    public bool Shows(LoaderParts part) => Parts.HasFlag(part);
}

public static partial class LoaderCatalog
{
    public static LoaderStyle Get(string id) => All.FirstOrDefault(s => s.Id == id) ?? All.First(s => s.Id == "classic-light");

    /// <summary>Roblox calls its normal release channel LIVE; players know it as production.</summary>
    public static string ChannelName(string channel) => channel.Equals("LIVE", StringComparison.OrdinalIgnoreCase) ? "production" : channel;

    /// <summary>The chosen launch window drawn inside a page, scaled to fit. It opens nothing.</summary>
    public static FrameworkElement Drawing(Settings settings, double width, double height)
    {
        var w = Create(settings);
        w.SetStatus("Installing Roblox...");
        w.SetProgress(0.45);
        w.SetGame("Crossroads", "Roblox", null, null);
        w.SetBuild("production", State.Load().InstalledVersion ?? "0.751.0.7511602");
        var drawing = ((StyledLoader)w).TakeDrawing();
        w.CloseLoader(); // it was never shown, but the app would wait for it when it exits
        return new System.Windows.Controls.Viewbox
        {
            Width = width, Height = height, Stretch = Stretch.Uniform, StretchDirection = System.Windows.Controls.StretchDirection.DownOnly,
            IsHitTestVisible = false, Focusable = false, Child = drawing,
        };
    }

    public static LoaderWindow Create(Settings settings) => Get(settings.LoaderStyle).Create(LoaderOptions.From(settings));
}

public record IconChoice(string Id, string Name);

public static class IconLibrary
{
    private static readonly Lazy<ImageSource> DefaultIcon = new(() => Largest(Pack("Assets/Icons/late-2015.ico")));

    internal static bool IsDefault(ImageSource icon) => DefaultIcon.IsValueCreated && ReferenceEquals(icon, DefaultIcon.Value);

    public static IReadOnlyList<IconChoice> All { get; } = new IconChoice[]
    {
        new("late-2015", "Late 2015"), new("early-2015", "Early 2015"), new("2022", "2022"), new("2019", "2019"),
        new("2017", "2017"), new("2011", "2011"), new("2008", "2008"), new("mimistrap", "Blimpstrap"), new("custom", "Custom file..."),
    };

    public static ImageSource Load(string id, string? customPath = null)
    {
        try
        {
            if (id == "custom" && File.Exists(customPath)) return Largest(new Uri(Path.GetFullPath(customPath)));
        }
        catch (Exception ex) { Logger.Write(ex, "Custom icon could not be read"); }
        if (id == "mimistrap") return Largest(Pack("Assets/mimistrap.ico"));
        if (id is "late-2015" or "custom" || All.All(i => i.Id != id)) return DefaultIcon.Value;
        return Largest(Pack($"Assets/Icons/{id}.ico"));
    }

    /// <summary>A real .ico on disk for shortcuts and native windows.</summary>
    public static string IcoFile(string id, string? customPath = null)
    {
        if (id == "custom" && File.Exists(customPath) && customPath.EndsWith(".ico", StringComparison.OrdinalIgnoreCase)) return customPath;
        if (id == "custom" || All.All(i => i.Id != id)) id = "late-2015";
        Paths.EnsureCreated();
        var target = Path.Combine(Paths.Icons, id + ".ico");
        using var src = Application.GetResourceStream(Pack(id == "mimistrap" ? "Assets/mimistrap.ico" : $"Assets/Icons/{id}.ico")).Stream;
        using var dst = File.Create(target);
        src.CopyTo(dst);
        return target;
    }

    private static Uri Pack(string path) => new($"pack://application:,,,/{path}");

    private static ImageSource Largest(Uri uri)
    {
        var frame = BitmapDecoder.Create(uri, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.OrderByDescending(f => f.PixelWidth).First();
        frame.Freeze();
        return frame;
    }
}
