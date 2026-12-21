using System.Diagnostics;

namespace Mimistrap.Core;

/// <summary>Update check, install, mods/flags, then start Roblox.</summary>
public class Launcher
{
    private readonly Settings _settings;
    private readonly State _state = State.Load();

    public event Action<string>? Status;
    public event Action<double?>? ProgressChanged; // null = indeterminate

    public Launcher(Settings settings) => _settings = settings;

    /// <summary>Installs or updates, then writes flags and mods. Returns the version to run.</summary>
    public async Task<string> PrepareAsync(CancellationToken ct)
    {
        Status?.Invoke("Checking for Roblox updates...");
        ProgressChanged?.Invoke(null);

        string versionGuid;
        try
        {
            var latest = await RobloxDeployment.GetLatestVersionAsync(_settings.Channel, ct);
            Logger.Write($"Latest {_settings.Channel}: {latest.Version} ({latest.VersionGuid})");

            if (_state.Reinstall || !RobloxDeployment.IsInstalled(latest.VersionGuid))
            {
                Status?.Invoke($"Installing Roblox {latest.Version}...");
                await RobloxDeployment.InstallAsync(_settings.Channel, latest.VersionGuid,
                    new Progress<(long done, long total)>(p =>
                        ProgressChanged?.Invoke(p.total == 0 ? null : (double)p.done / p.total)), ct);
                _state.Reinstall = false;
                _state.AppliedModFiles.Clear(); // fresh install, no mods applied yet
            }

            versionGuid = latest.VersionGuid;
            _state.InstalledVersionGuid = latest.VersionGuid;
            _state.InstalledVersion = latest.Version;
        }
        catch (Exception ex) when (ex is not OperationCanceledException
                                   && _state.InstalledVersionGuid is { } fallback
                                   && RobloxDeployment.IsInstalled(fallback))
        {
            Logger.Write(ex, "Update check failed, launching installed version");
            versionGuid = fallback;
        }

        if (_state.InstalledVersionGuid is null)
            throw new InvalidOperationException("Roblox is not installed and the update check failed.");

        Status?.Invoke("Applying settings...");
        ProgressChanged?.Invoke(null);
        Modifications.WriteFastFlags(versionGuid, _settings.FastFlags);
        Modifications.Apply(versionGuid, _state, _settings.ApplyModifications);
        _state.Save();
        return versionGuid;
    }

    public async Task<Process> PrepareAndLaunchAsync(string? launchUri, CancellationToken ct)
    {
        var versionGuid = await PrepareAsync(ct);
        ct.ThrowIfCancellationRequested();

        Status?.Invoke("Starting Roblox...");
        var exe = Path.Combine(RobloxDeployment.VersionDirectory(versionGuid), "RobloxPlayerBeta.exe");
        var args = string.IsNullOrWhiteSpace(launchUri) ? "--app" : launchUri;
        Logger.Write($"Launching {exe} {Redact(args)}");

        var process = Process.Start(new ProcessStartInfo(exe, args)
        {
            WorkingDirectory = Path.GetDirectoryName(exe)!,
            UseShellExecute = false,
        }) ?? throw new InvalidOperationException("Failed to start Roblox");

        // old versions can be removed once the new one is running
        _ = Task.Run(() =>
        {
            try { RobloxDeployment.Cleanup(versionGuid); } catch (Exception ex) { Logger.Write(ex, "Cleanup failed"); }
        });

        return process;
    }

    /// <summary>The launch URI carries an auth ticket; never write it to logs.</summary>
    private static string Redact(string args) =>
        System.Text.RegularExpressions.Regex.Replace(args, @"gameinfo:[^+]*", "gameinfo:<redacted>");
}
