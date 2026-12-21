using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mimistrap.Core;

namespace Mimistrap.Loaders;

/// <summary>What a launch window needs to know. Built from settings, also from unsaved ones for previews.</summary>
public record LoaderOptions(string Title, ImageSource Icon, bool Spin)
{
    public static LoaderOptions From(Settings s) =>
        new(string.IsNullOrWhiteSpace(s.LoaderTitle) ? "Roblox" : s.LoaderTitle, IconLibrary.Load(s.LoaderIcon, s.LoaderIconPath), s.LoaderSpin);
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

    protected void RequestCancel() => CancelRequested?.Invoke();

    public void CloseLoader()
    {
        _closingByCode = true;
        Close();
    }
}

public record LoaderStyle(string Id, string Name, string Era, Func<LoaderOptions, LoaderWindow> Create);

public static partial class LoaderCatalog
{
    public static LoaderStyle Get(string id) => All.FirstOrDefault(s => s.Id == id) ?? All[0];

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
