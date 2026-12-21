namespace Mimistrap.Loaders;

/// <summary>What a style draws from the settings. Every style shows the icon and the Roblox build, so those have no name here.</summary>
[Flags]
public enum LoaderParts { None = 0, Title = 1, BigLogo = 2, Sky = 4 }

public static partial class LoaderCatalog
{
    public static IReadOnlyList<LoaderStyle> All { get; } = new LoaderStyle[]
    {
        new("sky", "Blimp sky", "Blimpstrap", LoaderParts.Sky, o => new SkyLoader(o)),
        new("classic-light", "Classic white", "2014–2025", LoaderParts.Title | LoaderParts.BigLogo, o => new ClassicLoader(o, dark: false)),
        new("classic-dark", "Classic dark", "2014–2025", LoaderParts.Title | LoaderParts.BigLogo, o => new ClassicLoader(o, dark: true)),
        new("black", "Black", "~2025", LoaderParts.Title | LoaderParts.BigLogo, o => new BlackLoader(o)),
        new("legacy-2011", "Legacy", "2011–2014", LoaderParts.Title, o => new LegacyLoader(o, older: false)),
        new("legacy-2008", "Legacy", "2008–2011", LoaderParts.Title, o => new LegacyLoader(o, older: true)),
        new("vista", "Vista", "2008–2011", LoaderParts.Title, o => new VistaLoader(o)),
        new("glass", "Glass", "Modern", LoaderParts.BigLogo, o => new GlassLoader(o)),
        new("terminal", "Windows Terminal", "Modern", LoaderParts.Title, o => new TerminalLoader(o)),
    };
}
