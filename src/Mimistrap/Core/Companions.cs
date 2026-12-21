using System.Diagnostics;

namespace Mimistrap.Core;

/// <summary>A program the user wants open while playing.</summary>
public class Companion
{
    public string Path { get; set; } = "";
    public string Arguments { get; set; } = "";
    public bool CloseAfter { get; set; } = true;
}

/// <summary>A named set of FastFlags, kept as the same JSON that Export writes.</summary>
public class FlagProfile
{
    public string Name { get; set; } = "";
    public string Flags { get; set; } = "{}";
}

public static class Companions
{
    public static void Start(Settings s)
    {
        foreach (var c in s.Programs)
            try
            {
                if (!File.Exists(c.Path)) { Logger.Write("[WARN] A program that should start with Roblox is missing"); continue; }
                var open = Find(c.Path);
                foreach (var p in open) p.Dispose();
                if (open.Count > 0) continue; // a second Roblox window does not need a second copy
                Process.Start(new ProcessStartInfo(c.Path, c.Arguments) { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(c.Path) })?.Dispose();
            }
            catch (Exception ex) { Logger.Write(ex, "A program could not be started"); }
    }

    /// <summary>Asks them to close the way their X button does, so nothing unsaved is lost.</summary>
    public static void Close(Settings s)
    {
        foreach (var c in s.Programs.Where(c => c.CloseAfter))
            foreach (var p in Find(c.Path))
                using (p)
                    try { p.CloseMainWindow(); } catch (Exception ex) { Logger.Write(ex, "A program could not be closed"); }
    }

    private static List<Process> Find(string path)
    {
        var found = new List<Process>();
        foreach (var p in Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(path)))
        {
            string? own = null;
            try { own = p.MainModule?.FileName; } catch { }
            if (string.Equals(own, path, StringComparison.OrdinalIgnoreCase)) found.Add(p); else p.Dispose();
        }
        return found;
    }

    public static void SetPriority(Process roblox, string priority)
    {
        if (priority == "Normal") return;
        try { roblox.PriorityClass = priority == "High" ? ProcessPriorityClass.High : ProcessPriorityClass.AboveNormal; }
        catch (Exception ex) { Logger.Write(ex, "Roblox did not allow a different priority"); }
    }
}
