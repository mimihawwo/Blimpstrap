using System.Buffers.Binary;
using System.IO.Pipes;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mimistrap.Core;

public enum ActivityKind { Playing = 0, Competing = 5 }

/// <summary>What stands on a Discord profile. Pictures are web addresses or names from the application.</summary>
public record DiscordActivity(string Name, ActivityKind Kind = ActivityKind.Playing, string? Details = null, string? State = null, DateTime? Since = null,
    string? LargePicture = null, string? LargeText = null, string? SmallPicture = null, string? SmallText = null, string? ButtonLabel = null, string? ButtonUrl = null)
{
    /// <summary>The picture of Blimpstrap's Discord application.</summary>
    public const string Logo = "https://cdn.discordapp.com/app-icons/1576964354467831979/9562fc065a7894897d2f74c7ccab2e67.png?size=256";

    public JsonObject ToJson()
    {
        var o = new JsonObject { ["name"] = Fit(Name), ["type"] = (int)Kind, ["instance"] = false };
        if (Fit(Details) is { } d) o["details"] = d;
        if (Fit(State) is { } s) o["state"] = s;
        if (Since is { } t) o["timestamps"] = new JsonObject { ["start"] = new DateTimeOffset(t.ToUniversalTime()).ToUnixTimeMilliseconds() };
        var pictures = new JsonObject();
        void Add(string key, string? value) { if (value is not null) pictures[key] = value; }
        Add("large_image", LargePicture); Add("large_text", Fit(LargeText)); Add("small_image", SmallPicture); Add("small_text", Fit(SmallText));
        if (pictures.Count > 0) o["assets"] = pictures;
        if (ButtonLabel is not null && ButtonUrl is not null) o["buttons"] = new JsonArray(new JsonObject { ["label"] = ButtonLabel, ["url"] = ButtonUrl });
        return o;
    }

    /// <summary>Discord wants 2 to 128 characters.</summary>
    private static string? Fit(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Length < 2 ? s + "\u200b" : s.Length <= 128 ? s : s[..125] + "...";
}

/// <summary>
/// Talks to the Discord app on this PC through its local pipe. One application can show different names this way.
/// Waits quietly while Discord is closed. Always sends the newest activity, and none when it is disposed.
/// </summary>
public sealed class DiscordClient : IDisposable
{
    private readonly string _application, _pipe;
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _changed = new(0);
    private readonly Task _work;
    private volatile DiscordActivity? _wanted;

    /// <param name="pipe">Name of the pipe without its number. Another one for tests.</param>
    public DiscordClient(string application, string pipe = "discord-ipc-")
    {
        (_application, _pipe) = (application, pipe);
        _work = Task.Run(RunAsync);
    }

    /// <summary>Null shows nothing.</summary>
    public void Show(DiscordActivity? activity)
    {
        if (_wanted == activity) return;
        _wanted = activity;
        _changed.Release();
    }

    private async Task RunAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try { await TalkAsync(_stop.Token); }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (ex is IOException or TimeoutException or JsonException or ObjectDisposedException or UnauthorizedAccessException) { }
            catch (Exception ex) { Logger.Write(ex, "Discord"); }
            try { await Task.Delay(10_000, _stop.Token); } catch (OperationCanceledException) { }
        }
    }

    private async Task TalkAsync(CancellationToken ct)
    {
        await using var pipe = await ConnectAsync(ct);
        if (pipe is null) return;
        await SendAsync(pipe, 0, new JsonObject { ["v"] = 1, ["client_id"] = _application }, ct);
        var hello = await ReadAsync(pipe, ct);
        if ((string?)hello["evt"] != "READY") { Logger.Write("Discord did not accept the application"); return; }
        DiscordActivity? shown = null;
        using var gone = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var listen = ListenAsync(pipe, gone); // notices when Discord closes
        try
        {
            while (true)
            {
                var now = _wanted;
                if (now != shown) await SendAsync(pipe, 1, Command(now), gone.Token);
                shown = now;
                await _changed.WaitAsync(gone.Token);
                await Task.Delay(500, gone.Token); // several quick changes become one
            }
        }
        finally
        {
            if (shown is not null && pipe.IsConnected && ct.IsCancellationRequested)
                try
                {
                    using var last = new CancellationTokenSource(1000);
                    await SendAsync(pipe, 1, Command(null), last.Token);
                }
                catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException) { }
            gone.Cancel();
            await listen;
        }
    }

    private static JsonObject Command(DiscordActivity? activity) => new()
    {
        ["cmd"] = "SET_ACTIVITY", ["nonce"] = Guid.NewGuid().ToString(),
        ["args"] = new JsonObject { ["pid"] = Environment.ProcessId, ["activity"] = activity?.ToJson() },
    };

    private static async Task ListenAsync(Stream pipe, CancellationTokenSource gone)
    {
        try
        {
            while (true)
            {
                var answer = await ReadAsync(pipe, gone.Token);
                if ((string?)answer["evt"] == "ERROR") Logger.Write($"Discord: {answer["data"]?["message"]}");
            }
        }
        catch (Exception) { try { gone.Cancel(); } catch (ObjectDisposedException) { } }
    }

    private async Task<NamedPipeClientStream?> ConnectAsync(CancellationToken ct)
    {
        // listed, because asking for one by name already connects to it
        var open = Directory.GetFiles(@"\\.\pipe\").Select(Path.GetFileName).ToHashSet();
        for (int i = 0; i < 10; i++)
        {
            if (!open.Contains(_pipe + i)) continue;
            var pipe = new NamedPipeClientStream(".", _pipe + i, PipeDirection.InOut, PipeOptions.Asynchronous);
            try { await pipe.ConnectAsync(1000, ct); return pipe; }
            catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException) { await pipe.DisposeAsync(); }
        }
        return null;
    }

    // a message is its kind, its length and JSON
    public static async Task SendAsync(Stream pipe, int kind, JsonObject message, CancellationToken ct)
    {
        var text = JsonSerializer.SerializeToUtf8Bytes(message);
        var all = new byte[8 + text.Length];
        BinaryPrimitives.WriteInt32LittleEndian(all, kind);
        BinaryPrimitives.WriteInt32LittleEndian(all.AsSpan(4), text.Length);
        text.CopyTo(all, 8);
        await pipe.WriteAsync(all, ct);
        await pipe.FlushAsync(ct);
    }

    public static async Task<JsonNode> ReadAsync(Stream pipe, CancellationToken ct)
    {
        var head = new byte[8];
        await pipe.ReadExactlyAsync(head, ct);
        int length = BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(4));
        if (length is < 0 or > 1 << 20) throw new IOException("Unexpected answer from Discord.");
        var text = new byte[length];
        await pipe.ReadExactlyAsync(text, ct);
        return JsonNode.Parse(text) ?? new JsonObject();
    }

    public void Dispose()
    {
        _stop.Cancel();
        try { _work.Wait(1500); } catch (AggregateException) { }
    }
}
