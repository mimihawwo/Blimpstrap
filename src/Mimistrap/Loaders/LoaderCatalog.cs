namespace Mimistrap.Loaders;

public static partial class LoaderCatalog
{
    public static IReadOnlyList<LoaderStyle> All { get; } = new LoaderStyle[]
    {
        new("sky", "Blimp sky", "Blimpstrap", o => new SkyLoader(o)),
        new("classic-light", "Classic white", "2014–2025", o => new ClassicLoader(o, dark: false)),
        new("classic-dark", "Classic dark", "2014–2025", o => new ClassicLoader(o, dark: true)),
        new("black", "Black", "~2025", o => new BlackLoader(o)),
        new("legacy-2011", "Legacy", "2011–2014", o => new LegacyLoader(o, older: false)),
        new("legacy-2008", "Legacy", "2008–2011", o => new LegacyLoader(o, older: true)),
        new("vista", "Vista", "2008–2011", o => new VistaLoader(o)),
        new("glass", "Glass", "Modern", o => new GlassLoader(o)),
        new("terminal", "Windows Terminal", "Modern", o => new TerminalLoader(o)),
    };
}
