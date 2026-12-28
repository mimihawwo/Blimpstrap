using System.Diagnostics;

namespace Mimistrap.Core;

public record LaunchResult(Process Process, HashSet<string> LogsBefore, bool OnlyClient)
{
    /// <summary>The game in the link that started Roblox.</summary>
    public long? Place { get; init; }
    public string VersionGuid { get; init; } = "";
    public FleasionStart Fleasion { get; init; } = new(false);
}

/// <summary>Update check, install, mods/flags, then start Roblox. Runs off the UI thread.</summary>
public class Launcher
{
    private readonly Settings _settings;
    private readonly State _state = State.Load();

    public event Action<string>? Status;
    public event Action<double?>? ProgressChanged; // null = indeterminate

    /// <summary>Roblox version that is about to be installed or started.</summary>
    public event Action<ClientVersion>? BuildFound;

    public Launcher(Settings settings) => _settings = settings;

    /// <summary>Installs or updates, then writes flags and mods. Returns the version to run.</summary>
    /// <param name="allowFallback">Use the installed version when the update fails. Never applies to a requested repair.</param>
    public async Task<string> PrepareAsync(CancellationToken ct, bool allowFallback = true)
    {
        var chosen = _settings.RobloxVersion; // null = always the newest
        Status?.Invoke(chosen is null ? "Checking for Roblox updates..." : "Checking Roblox...");
        ProgressChanged?.Invoke(null);
        using var installLock = await RobloxDeployment.LockAsync(ct);

        string versionGuid;
        try
        {
            var latest = chosen is null ? await RobloxDeployment.GetLatestVersionAsync(_settings.Channel, ct) : new ClientVersion(Builds.NumberOf(chosen), chosen);
            Logger.Write($"{(chosen is null ? "Latest" : "Chosen")}: {latest.Version} ({latest.VersionGuid})");
            BuildFound?.Invoke(latest);

            if (_state.Reinstall || !RobloxDeployment.IsInstalled(latest.VersionGuid))
            {
                if (chosen is not null && !await Builds.ExistsAsync(chosen, ct))
                    throw new InvalidOperationException($"Roblox no longer offers {latest.Version}. Pick another one under Roblox versions.");
                Status?.Invoke($"Installing Roblox {latest.Version}...");
                await RobloxDeployment.InstallAsync(_settings.Channel, latest.VersionGuid,
                    (done, total) => ProgressChanged?.Invoke(total == 0 ? null : (double)done / total), ct);
                _state.Reinstall = false;
                _state.AppliedModFiles.Clear(); // fresh install, no mods applied yet
            }

            versionGuid = latest.VersionGuid;
            _state.NewestVersionGuid ??= _state.InstalledVersionGuid; // up to 0.9.1 only the newest was ever installed
            _state.InstalledVersionGuid = latest.VersionGuid;
            _state.InstalledVersion = chosen is null ? latest.Version : Builds.NumberOf(chosen); // the number may only be known once it is installed
            if (chosen is null) _state.NewestVersionGuid = latest.VersionGuid;
            _state.VersionsMarked = true;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && allowFallback && chosen is null && !_state.Reinstall
                                   && _state.InstalledVersionGuid is { } fallback
                                   && RobloxDeployment.IsInstalled(fallback))
        {
            Logger.Write(ex, "Update check failed, launching installed version");
            BuildFound?.Invoke(new(_state.InstalledVersion ?? fallback, fallback));
            versionGuid = fallback;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException("Roblox's servers took too long to answer. Check your connection and try again.", ex);
        }

        ct.ThrowIfCancellationRequested();
        Status?.Invoke("Applying settings...");
        ProgressChanged?.Invoke(null);
        var launchFlags = _settings.LaunchFastFlags();
        if (ShaderFrameLimit.ShadersReady(_settings))
            Logger.Write("MSAA turned off (FIntDebugForceMSAASamples=1) while shaders are active");
        Modifications.WriteFastFlags(versionGuid, launchFlags);
        Modifications.Apply(versionGuid, _state, _settings);
        _state.Save();
        return versionGuid;
    }

    public async Task<LaunchResult> PrepareAndLaunchAsync(string? launchUri, CancellationToken ct)
    {
        var versionGuid = await PrepareAsync(ct);
        ct.ThrowIfCancellationRequested();

        // BlimpShade needs a patched Roblox, which Blimpstrap cannot detect. When Roblox installs a new
        // build, switch the confirmation off so an unpatched build is never injected into or flagged.
        bool wasPatched = _settings.ShadersPatched;
        BlimpShade.ConfirmPatchedForLaunch(_settings, _state, versionGuid);
        if (wasPatched && !_settings.ShadersPatched)
            Modifications.WriteFastFlags(versionGuid, _settings.LaunchFastFlags());

        if (_settings.ShadersVersion != "Official" && BlimpShade.IsInstalled)
            try { BlimpShade.Configure(_settings); } catch (Exception ex) { Logger.Write(ex, "BlimpShade settings could not be written"); }

        var fleasion = await Fleasion.PrepareAsync(_settings, _state, versionGuid, s => Status?.Invoke(s), ct);
        // it has a page for the same file and may have put its own version there while it closed or started
        if (fleasion.InUse) Modifications.WriteFastFlags(versionGuid, _settings.LaunchFastFlags());
        _state.Save();
        ct.ThrowIfCancellationRequested();

        Status?.Invoke("Starting Roblox...");
        var exe = Path.Combine(RobloxDeployment.VersionDirectory(versionGuid), "RobloxPlayerBeta.exe");
        // The link carries a login ticket and private server codes, so nothing from it is ever logged.
        Logger.Write($"Launching {exe} ({(string.IsNullOrWhiteSpace(launchUri) ? "app" : "link")})");

        var start = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = false };
        start.ArgumentList.Add(string.IsNullOrWhiteSpace(launchUri) ? "--app" : launchUri);

        // taken as late as possible, so only this client's log counts as new
        var onlyClient = LaunchController.RunningClients() == 0;
        if (onlyClient) ShaderFrameLimit.Apply(_settings);
        var logs = ActivityWatcher.ExistingLogs();
        var process = Process.Start(start) ?? throw new InvalidOperationException("Failed to start Roblox");
        return new LaunchResult(process, logs, onlyClient) { Fleasion = fleasion, VersionGuid = versionGuid };
    }
}
