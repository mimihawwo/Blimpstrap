using System.Text.Json;

namespace Mimistrap.Core;

public record HistoryEntry(long PlaceId, string Name, DateTime JoinedAt);

/// <summary>Games played recently. Local file only, five days or 50 entries.</summary>
public static class History
{
    private const int MaxEntries = 50;

    public static List<HistoryEntry> Load()
    {
        try
        {
            if (File.Exists(Paths.HistoryFile))
            {
                var all = JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(Paths.HistoryFile)) ?? new();
                var recent = all.Where(e => e.JoinedAt > DateTime.UtcNow.AddDays(-5)).ToList();
                if (recent.Count == 0) Clear();
                else if (recent.Count != all.Count) Write(recent); // old games leave the disk too, not only the list
                return recent;
            }
        }
        catch (Exception ex) { Logger.Write(ex, "History could not be read"); }
        return new();
    }

    public static void Add(GameSession s, string name)
    {
        try
        {
            var list = Load();
            list.Insert(0, new(s.PlaceId, name, s.JoinedAt)); // never the server
            Write(list.Take(MaxEntries));
        }
        catch (Exception ex) { Logger.Write(ex, "History could not be written"); }
    }

    private static void Write(IEnumerable<HistoryEntry> list) => File.WriteAllText(Paths.HistoryFile, JsonSerializer.Serialize(list));

    public static void Clear()
    {
        if (File.Exists(Paths.HistoryFile)) File.Delete(Paths.HistoryFile);
    }
}
