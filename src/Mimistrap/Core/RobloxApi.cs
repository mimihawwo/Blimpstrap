using System.Text.Json;

namespace Mimistrap.Core;

public record GameInfo(long PlaceId, long UniverseId, string Name, string Creator, bool CreatorVerified, string? IconUrl);

public static class RobloxApi
{
    /// <summary>A picture from Roblox, or null when it can't be loaded. Safe to use on any thread.</summary>
    public static async Task<System.Windows.Media.ImageSource?> GetPictureAsync(string? url, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(url)) return null;
        try
        {
            using var data = new MemoryStream(await Http.Client.GetByteArrayAsync(url, ct));
            var frame = System.Windows.Media.Imaging.BitmapFrame.Create(data, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            frame.Freeze();
            return frame;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested) { Logger.Write(ex, "A game picture could not be loaded"); return null; }
    }

    /// <summary>The address of the wide picture on a game's page.</summary>
    public static async Task<string?> GetWidePictureAsync(long universeId, CancellationToken ct = default)
    {
        try
        {
            using var t = JsonDocument.Parse(await Http.Client.GetStringAsync(
                $"https://thumbnails.roblox.com/v1/games/multiget/thumbnails?universeIds={universeId}&countPerUniverse=1&defaults=true&size=768x432&format=Png&isCircular=false", ct));
            return t.RootElement.GetProperty("data")[0].GetProperty("thumbnails")[0].GetProperty("imageUrl").GetString();
        }
        catch (Exception ex) when (!ct.IsCancellationRequested) { Logger.Write(ex, "Wide picture lookup failed"); return null; }
    }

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
