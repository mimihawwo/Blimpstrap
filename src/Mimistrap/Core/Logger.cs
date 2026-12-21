namespace Mimistrap.Core;

public static class Logger
{
    private static readonly object Gate = new();
    private static string? _file;

    public static void Init()
    {
        Paths.EnsureCreated();
        _file = Path.Combine(Paths.Logs, $"Blimpstrap_{DateTime.Now:yyyyMMdd_HHmmss}_{Environment.ProcessId}.log");

        // keep the last 20 logs
        foreach (var old in new DirectoryInfo(Paths.Logs).GetFiles("*.log")
                     .OrderByDescending(f => f.CreationTimeUtc).Skip(20))
        {
            try { old.Delete(); } catch { }
        }
    }

    public static void Write(string message)
    {
        var line = $"{DateTime.Now:HH:mm:ss.fff} {message}";
        System.Diagnostics.Debug.WriteLine(line);
        if (_file is null) return;
        lock (Gate)
        {
            try { File.AppendAllText(_file, line + Environment.NewLine); } catch { }
        }
    }

    public static void Write(Exception ex, string context) => Write($"[ERROR] {context}: {ex}");
}
