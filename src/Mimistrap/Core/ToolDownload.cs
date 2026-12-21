using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Mimistrap.Core;

public record ToolRelease(string Version, string Url, string Sha256, long Size);

/// <summary>Downloads companion tools from their own GitHub releases and checks them against the published hash.</summary>
public static class ToolDownload
{
    /// <summary>Newest finished release that has a matching file, or null.</summary>
    public static async Task<ToolRelease?> LatestAsync(string repo, string filePattern, CancellationToken ct = default) =>
        Pick(await TextAsync($"https://api.github.com/repos/{repo}/releases?per_page=30", ct), filePattern);

    public static ToolRelease? Pick(string json, string filePattern)
    {
        using var doc = JsonDocument.Parse(json);
        foreach (var r in doc.RootElement.EnumerateArray())
        {
            if (r.GetProperty("prerelease").GetBoolean() || r.GetProperty("draft").GetBoolean()) continue;
            foreach (var a in r.GetProperty("assets").EnumerateArray())
            {
                if (!Regex.IsMatch(a.GetProperty("name").GetString()!, filePattern)) continue;
                var digest = a.TryGetProperty("digest", out var d) ? d.GetString() : null;
                if (digest?.StartsWith("sha256:") != true) continue; // nothing to check the download against
                return new(r.GetProperty("tag_name").GetString()!, a.GetProperty("browser_download_url").GetString()!, digest[7..], a.GetProperty("size").GetInt64());
            }
        }
        return null;
    }

    public static async Task<string> TextAsync(string url, CancellationToken ct = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try { return await Http.Client.GetStringAsync(url, timeout.Token); }
        catch (HttpRequestException ex) when (ex.StatusCode is System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.TooManyRequests)
        {
            throw new HttpRequestException("GitHub gets too many questions from this connection. Try again in an hour.", ex, ex.StatusCode);
        }
    }

    public static async Task DownloadAsync(ToolRelease release, string target, Action<double>? progress, CancellationToken ct = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var part = target + ".part";
        try
        {
            using (var response = await Http.Client.GetAsync(release.Url, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                response.EnsureSuccessStatusCode();
                await using var input = await response.Content.ReadAsStreamAsync(ct);
                await using var output = File.Create(part);
                var buffer = new byte[81920];
                long done = 0;
                for (int n; (n = await input.ReadAsync(buffer, ct)) > 0;)
                {
                    done += n;
                    if (done > release.Size) throw new InvalidDataException("The download is larger than expected.");
                    await output.WriteAsync(buffer.AsMemory(0, n), ct);
                    progress?.Invoke((double)done / release.Size);
                }
            }
            string hash;
            await using (var check = File.OpenRead(part)) hash = Convert.ToHexString(await SHA256.HashDataAsync(check, ct));
            if (!hash.Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The download does not match the file its makers published, so it was thrown away.");
            File.Move(part, target, true);
        }
        finally { File.Delete(part); }
    }
}
