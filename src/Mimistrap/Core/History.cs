using System.Text.Json;

namespace Mimistrap.Core;

public record HistoryEntry(long PlaceId, string Name, DateTime JoinedAt, ServerType ServerType, string? JobId);

/// <summary>Games played recently. Local file only, five days or 50 entries.</summary>
public static class History
{
    private const int MaxEntries = 50;

    public static List<HistoryEntry> Load()
    {
        try
        {
            if (File.Exists(Paths.HistoryFile))
                return (JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(Paths.HistoryFile)) ?? new())
                    .Where(e => e.JoinedAt > DateTime.UtcNow.AddDays(-5)).ToList();
        }
        catch (Exception ex) { Logger.Write(ex, "History could not be read"); }
        return new();
    }

    public static void Add(GameSession s, string name)
    {
        try
        {
            var list = Load();
            // private and reserved server ids are never stored
            list.Insert(0, new(s.PlaceId, name, s.JoinedAt, s.ServerType, s.ServerType == ServerType.Public ? s.JobId : null));
            File.WriteAllText(Paths.HistoryFile, JsonSerializer.Serialize(list.Take(MaxEntries)));
        }
        catch (Exception ex) { Logger.Write(ex, "History could not be written"); }
    }

    public static void Clear()
    {
        if (File.Exists(Paths.HistoryFile)) File.Delete(Paths.HistoryFile);
    }
}
