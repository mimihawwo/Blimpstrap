namespace Mimistrap.Core;

/// <summary>
/// Without a frame limit Roblox fills the graphics card, and the shaders wait: the picture then stutters although Roblox counts many
/// frames. With a limit every frame is shown. Roblox's own setting is lowered for the session and put back afterwards.
/// </summary>
public static class ShaderFrameLimit
{
    /// <summary>Right before Roblox starts, while none is open.</summary>
    public static void Apply(Settings settings)
    {
        Restore(); // a session that was cut off, or the shaders were turned off since
        int limit = settings.ShadersEnabled && Shaders.IsInstalled ? settings.ShadersFrameLimit : 0;
        if (limit <= 0) return;
        try
        {
            var now = RobloxSettings.Load().Get(RobloxSettings.FrameRate);
            if (int.TryParse(now, out var own) && own > 0 && own <= limit) return; // already low enough
            var state = State.Load();
            state.FrameRateBefore = now;
            state.FrameRateForShaders = limit.ToString();
            state.Save(); // first, so it can always be put back
            RobloxSettings.Set(RobloxSettings.FrameRate, state.FrameRateForShaders);
            Logger.Write($"Roblox frame rate limited to {limit} for the shaders");
        }
        catch (Exception ex) { Logger.Write(ex, "The frame rate could not be limited"); } // everything works without it
    }

    /// <summary>After the last Roblox window is closed. A limit that was changed in the meantime stays.</summary>
    public static void Restore()
    {
        try
        {
            var state = State.Load();
            if (state.FrameRateBefore is not { } before) return;
            if (RobloxSettings.Load().Get(RobloxSettings.FrameRate) == state.FrameRateForShaders) RobloxSettings.Set(RobloxSettings.FrameRate, before);
            state.FrameRateBefore = state.FrameRateForShaders = null;
            state.Save();
        }
        catch (Exception ex) { Logger.Write(ex, "The frame rate limit could not be put back"); } // tried again before the next start
    }
}
