using System.Text.Json;

namespace Mimistrap.Core;

public record GameInfo(long PlaceId, long UniverseId, string Name, string Creator, bool CreatorVerified, string? IconUrl);

public static class RobloxApi
{
    private static readonly Dictionary<long, GameInfo> Cache = new();

    public static async Task<GameInfo?> GetGameInfoAsync(long placeId)
    {
        if (Cache.TryGetValue(placeId, out var cached)) return cached;
        try
        {
            using var u = JsonDocument.Parse(await Http.Client.GetStringAsync(
                $"https://apis.roblox.com/universes/v1/places/{placeId}/universe"));
            var universeId = u.RootElement.GetProperty("universeId").GetInt64();

            using var g = JsonDocument.Parse(await Http.Client.GetStringAsync(
                $"https://games.roblox.com/v1/games?universeIds={universeId}"));
            var game = g.RootElement.GetProperty("data")[0];
            var creator = game.GetProperty("creator");

            string? icon = null;
            try
            {
                using var t = JsonDocument.Parse(await Http.Client.GetStringAsync(
                    $"https://thumbnails.roblox.com/v1/games/icons?universeIds={universeId}&returnPolicy=PlaceHolder&size=512x512&format=Png&isCircular=false"));
                icon = t.RootElement.GetProperty("data")[0].GetProperty("imageUrl").GetString();
            }
            catch (Exception ex) { Logger.Write(ex, "Icon lookup failed"); }

            var info = new GameInfo(placeId, universeId,
                game.GetProperty("name").GetString() ?? "Roblox",
                creator.GetProperty("name").GetString() ?? "",
                creator.TryGetProperty("hasVerifiedBadge", out var v) && v.GetBoolean(),
                icon);
            Cache[placeId] = info;
            return info;
        }
        catch (Exception ex)
        {
            Logger.Write(ex, $"Game info lookup failed for place {placeId}");
            return null;
        }
    }
}
