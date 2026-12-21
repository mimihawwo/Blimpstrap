using System.IO.Pipes;
using Mimistrap.Core;

namespace Mimistrap.Tests;

public class DiscordTests
{
    [Fact]
    public void Settings_window_competes_only_while_roblox_is_open()
    {
        Assert.Equal(ActivityKind.Playing, EditorPresence.KindFor(0));
        Assert.Equal(ActivityKind.Competing, EditorPresence.KindFor(2));
    }

    [Theory]
    [InlineData("", "1576964354467831979")]
    [InlineData("not a number", "1576964354467831979")]
    [InlineData("1234567890", "1234567890")]
    public void Uses_our_application_unless_the_user_has_one(string id, string used) =>
        Assert.Equal(used, new Settings { DiscordAppId = id }.DiscordApplication);

    [Fact]
    public async Task Says_hello_shows_the_newest_activity_and_clears_it_at_the_end()
    {
        var name = $"blimp-test-{Guid.NewGuid():N}-";
        await using var discord = new NamedPipeServerStream(name + "0", PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        using var limit = new CancellationTokenSource(20_000);
        var client = new DiscordClient("42", name);
        client.Show(new DiscordActivity("Roblox", Details: "X", ButtonLabel: "Go", ButtonUrl: "https://example.com"));
        await discord.WaitForConnectionAsync(limit.Token);
        Assert.Equal("42", (string?)(await DiscordClient.ReadAsync(discord, limit.Token))["client_id"]);
        await DiscordClient.SendAsync(discord, 1, new() { ["evt"] = "READY" }, limit.Token);

        var first = (await DiscordClient.ReadAsync(discord, limit.Token))["args"]!["activity"]!;
        Assert.Equal(("Roblox", "X\u200b", "Go"), ((string?)first["name"], (string?)first["details"], (string?)first["buttons"]![0]!["label"]));
        client.Show(new DiscordActivity("Blimpstrap", ActivityKind.Competing));
        var second = (await DiscordClient.ReadAsync(discord, limit.Token))["args"]!["activity"]!;
        Assert.Equal(("Blimpstrap", 5), ((string?)second["name"], (int)second["type"]!));

        var closing = Task.Run(client.Dispose);
        var last = await DiscordClient.ReadAsync(discord, limit.Token);
        Assert.Null(last["args"]!["activity"]);
        await closing;
    }
}
