namespace Mimistrap.Core;

/// <summary>
/// Without a frame limit Roblox fills the graphics card, and the shaders wait: the picture then stutters although Roblox counts many
/// frames. With a limit every frame is shown. Roblox's own setting is lowered for the session and put back afterwards.
/// </summary>
public static class ShaderFrameLimit
{
    /// <summary>
    /// The highest rate that shows every frame equally long: 72 on a 144 Hz screen, 80 on 240 Hz. 90 frames on 144 Hz stay for one
    /// refresh and then for two, which looks like stutter.
    /// </summary>
    public static int ForScreen(int rate)
    {
        if (rate < 50) return 60; // Windows doesn't know, or a very slow screen
        int parts = rate <= 100 ? 1 : (int)Math.Ceiling(rate / 90.0);
        return (int)Math.Round(rate / (double)parts);
    }

    /// <summary>True when shaders are switched on and the chosen backend is ready to run.</summary>
    public static bool ShadersReady(Settings settings) => settings.ShadersEnabled && (settings.ShadersVersion == "Official"
        ? Shaders.IsInstalled
        : BlimpShade.IsInstalled ? settings.ShadersPatched : Shaders.IsInstalled);

    /// <summary>Right before Roblox starts, while none is open.</summary>
    public static void Apply(Settings settings)
    {
        Restore(); // a session that was cut off, or the shaders were turned off since
        int limit = ShadersReady(settings) ? settings.ShadersFrameLimit : 0;
        if (limit == -1) limit = ForScreen(Shaders.ScreenRate());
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
