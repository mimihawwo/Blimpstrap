using DiscordRPC;
using Mimistrap.Core;

namespace Mimistrap.Tests;

public class DiscordTests
{
    [Fact]
    public void Settings_window_competes_only_while_roblox_is_open()
    {
        Assert.Equal(ActivityType.Playing, EditorPresence.TypeFor(0));
        Assert.Equal(ActivityType.Competing, EditorPresence.TypeFor(2));
    }

    [Theory]
    [InlineData("", true, false)]
    [InlineData("not a number", true, false)]
    [InlineData("1234567890", false, false)]
    [InlineData("1234567890", true, true)]
    public void Settings_window_is_shown_only_with_an_id(string id, bool on, bool shown) =>
        Assert.Equal(shown, EditorPresence.Wanted(new Settings { DiscordEditorAppId = id, DiscordWhileEditing = on }));
}
