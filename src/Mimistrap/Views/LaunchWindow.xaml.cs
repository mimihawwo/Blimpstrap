using System.Diagnostics;
using System.Windows;
using Mimistrap.Core;

namespace Mimistrap.Views;

public partial class LaunchWindow : Window
{
    private readonly string? _launchUri;
    private readonly CancellationTokenSource _cts = new();

    public LaunchWindow(string? launchUri)
    {
        _launchUri = launchUri;
        InitializeComponent();
        MouseLeftButtonDown += (_, _) => DragMove();
        Loaded += async (_, _) => await RunAsync();
    }

    private async Task RunAsync()
    {
        var settings = Settings.Load();
        var launcher = new Launcher(settings);
        launcher.Status += s => Dispatcher.Invoke(() => StatusText.Text = s);
        launcher.ProgressChanged += p => Dispatcher.Invoke(() =>
        {
            Progress.IsIndeterminate = p is null;
            if (p is { } v) Progress.Value = v * 100;
        });

        Process roblox;
        var launchedAt = DateTime.Now;
        try
        {
            roblox = await launcher.PrepareAndLaunchAsync(_launchUri, _cts.Token);
        }
        catch (OperationCanceledException)
        {
            Application.Current.Shutdown();
            return;
        }
        catch (Exception ex)
        {
            Logger.Write(ex, "Launch failed");
            MessageBox.Show($"Could not launch Roblox:\n\n{ex.Message}", "Mimistrap", MessageBoxButton.OK, MessageBoxImage.Error);
            Application.Current.Shutdown();
            return;
        }

        Hide();
        await WatchAsync(settings, roblox, launchedAt);
        Application.Current.Shutdown();
    }

    /// <summary>Stays in the background while Roblox runs to drive Discord presence.</summary>
    private static async Task WatchAsync(Settings settings, Process roblox, DateTime launchedAt)
    {
        if (!settings.DiscordRpcEnabled || string.IsNullOrWhiteSpace(settings.DiscordAppId))
            return;

        // only one Mimistrap instance should drive presence
        using var mutex = new Mutex(true, "Mimistrap_ActivityWatcher", out var owned);
        if (!owned) return;

        using var cts = new CancellationTokenSource();
        using var presence = new DiscordPresence(settings);
        var watcher = new ActivityWatcher();
        watcher.GameJoined += s => _ = presence.ShowGameAsync(s);
        watcher.GameLeft += presence.Clear;

        var watchTask = watcher.WatchAsync(launchedAt, cts.Token);
        await roblox.WaitForExitAsync();
        cts.Cancel();
        try { await watchTask; } catch (OperationCanceledException) { }
        Logger.Write("Roblox exited");
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => _cts.Cancel();
}
