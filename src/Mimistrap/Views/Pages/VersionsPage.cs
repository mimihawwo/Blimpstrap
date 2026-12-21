using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Mimistrap.Core;

namespace Mimistrap.Views.Pages;

/// <summary>Installs any build Roblox still offers, and picks the one that starts.</summary>
public class VersionsPage : SettingsPage
{
    public override string Title => "Roblox versions";
    public override string Group => "Main";
    public override string Glyph => "\uE8F1";

    private const int Step = 15;
    private readonly SettingRow _default, _get;
    private readonly Button _newest, _install, _more;
    private readonly TextBox _name = new() { Width = 260 }, _filter = new() { Width = 200 };
    private readonly StackPanel _here = new(), _list = new();
    private readonly TextBlock _note = Ui.Muted("");

    private List<RobloxBuild> _all = [];
    private readonly Dictionary<string, bool> _exists = [];
    private string? _latest;
    private int _show = Step, _turn;
    private bool _loading;
    private CancellationTokenSource? _job;

    public VersionsPage(Settings settings) : base(settings, "Go back to an older Roblox, or keep several. The one you choose starts from every shortcut and from the Play button on the website.")
    {
        Section("Starts by default");
        _default = Row("Roblox", "", _newest = Ui.Button("Always the newest", () => Use(null)), "default latest version launch update");
        _default.Help("With an older build, Roblox is no longer updated. Roblox decides how long an old build may still join games, and old builds miss newer security fixes.");

        Section("On this PC");
        Add(_here);

        Section("Get another version", "Everything downloads from Roblox itself. Older builds than April 2024 were deleted by Roblox.");
        _get = Row("By name or link", "", Ui.Across(_name, _install = Ui.Button("Install", InstallTyped, accent: true)), "rdd version hash guid download downgrade weao");
        _name.TextChanged += (_, _) => { if (_job is null) ShowTyped(); };
        Row("Search the list", "By number, name or date, such as 0.740, c1f9 or Oct 2026.", _filter, "builds history older");
        _filter.TextChanged += (_, _) => { _show = Step; _ = ShowListAsync(); };
        Add(_list);
        _note.Margin = new Thickness(2, 4, 0, 8);
        Add(_note);
        _more = Ui.Button("Show more", () => { _show += Step; _ = ShowListAsync(); });
        _more.HorizontalAlignment = HorizontalAlignment.Left;
        Add(_more);
        ShowTyped();
    }

    public override void OnShown()
    {
        ShowInstalled();
        if (Screenshots.Active)
        {
            _all = [new("version-c1f9d027352b4852", "0.751.0.7511602", new(2026, 12, 18)), new("version-43c2aca1168645f1", "0.751.0.7511594", new(2026, 12, 17)), new("version-70bb79661b974de9", "0.750.0.7502041", new(2026, 12, 7))];
            _latest = _all[0].Id;
            foreach (var b in _all) _exists[b.Id] = true;
            _ = ShowListAsync();
        }
        else if (_all.Count == 0 && !_loading) _ = LoadAsync();
        else _ = ShowListAsync();
    }

    private async Task LoadAsync()
    {
        _loading = true;
        _note.Text = "Loading the list...";
        _more.Visibility = Visibility.Collapsed;
        try
        {
            var latest = RobloxDeployment.GetLatestVersionAsync(Settings.Channel);
            _all = await Task.Run(() => Builds.LoadAsync());
            try { _latest = (await latest).VersionGuid; } catch (Exception ex) { Logger.Write(ex, "The newest build is unknown"); }
        }
        catch (Exception ex) { Logger.Write(ex, "The list of builds can't be loaded"); _note.Text = ex.Message; return; }
        finally { _loading = false; }
        ShowInstalled();
        await ShowListAsync();
    }

    private static string Describe(RobloxBuild b) => b.Date is { } d ? $"{Day(d)}  ·  {b.Id}" : b.Id;
    private static string Day(DateTime d) => d.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>A line of a list: number, date and name on the left, buttons on the right.</summary>
    private Border Line(RobloxBuild b, params FrameworkElement[] actions)
    {
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(Ui.Text((b.Version.Length > 0 ? b.Version : b.Id) + (b.Id == _latest ? "   Newest" : ""), 14));
        words.Children.Add(Ui.Muted(Describe(b)));
        var line = new DockPanel();
        var buttons = Ui.Across([.. actions, Ui.Button("Copy name", () => Ui.Try(() => Clipboard.SetText(b.Id)))]);
        foreach (var button in buttons.Children.OfType<Button>()) System.Windows.Automation.AutomationProperties.SetName(button, $"{button.Content} {b.Version}");
        buttons.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(buttons, Dock.Right);
        line.Children.Add(buttons);
        line.Children.Add(words);
        var card = new Border { Child = line };
        card.SetResourceReference(StyleProperty, "Card");
        return card;
    }

    private void ShowInstalled()
    {
        var chosen = Settings.RobloxVersion;
        var here = Screenshots.Active ? [new("version-c1f9d027352b4852", "0.751.0.7511602", new(2026, 12, 18)), new RobloxBuild("version-70bb79661b974de9", "0.750.0.7502041", new(2026, 12, 7))] : Builds.Installed();
        _default.Description = chosen is null ? "Always the newest. Roblox updates by itself."
            : $"{here.Find(b => b.Id == chosen)?.Version ?? Builds.NumberOf(chosen)}  ·  {chosen}" + (here.Any(b => b.Id == chosen) ? "" : "\nNot installed yet. It installs on the next launch.");
        _newest.IsEnabled = chosen is not null;
        _here.Children.Clear();
        foreach (var b in here)
        {
            var use = Ui.Button(b.Id == chosen ? "Default" : "Make default", () => Use(b.Id), accent: b.Id != chosen);
            use.IsEnabled = b.Id != chosen;
            var remove = Ui.Button("Remove", () => _ = RemoveAsync(b));
            remove.IsEnabled = b.Id != chosen && _job is null;
            _here.Children.Add(Line(b, use, remove));
        }
        if (here.Count == 0) _here.Children.Add(Ui.Muted("No Roblox yet. It installs on the first launch, or pick one below."));
    }

    /// <summary>Builds that Roblox has deleted are left out, so each one is asked for once before it shows.</summary>
    private async Task ShowListAsync()
    {
        if (_all.Count == 0) return;
        var turn = ++_turn;
        var words = _filter.Text.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var hits = _all.Where(b => words.All($"{b.Version} {Describe(b)}".ToLowerInvariant().Contains)).ToList();
        var ready = new List<RobloxBuild>();
        int next = 0;
        try
        {
            while (ready.Count < _show && next < hits.Count)
            {
                var part = hits.Skip(next).Take(_show - ready.Count).ToList();
                next += part.Count;
                var ask = part.Where(b => !_exists.ContainsKey(b.Id)).ToList();
                if (ask.Count > 0) _note.Text = "Checking what Roblox still offers...";
                var answers = await Task.WhenAll(ask.Select(b => Builds.ExistsAsync(b.Id)));
                for (int i = 0; i < ask.Count; i++) _exists[ask[i].Id] = answers[i];
                if (turn != _turn) return; // something else was typed meanwhile
                ready.AddRange(part.Where(b => _exists[b.Id]));
            }
        }
        catch (Exception ex)
        {
            Logger.Write(ex, "Builds can't be checked");
            if (turn == _turn) _note.Text = "Roblox's server can't be reached. Check your connection.";
            return;
        }
        _list.Children.Clear();
        foreach (var b in ready)
        {
            bool here = RobloxDeployment.IsInstalled(b.Id);
            var get = Ui.Button(here ? "Installed" : "Install", () => _ = InstallAsync(b.Id));
            get.IsEnabled = !here && _job is null;
            _list.Children.Add(Line(b, get));
        }
        _note.Text = ready.Count == 0 ? "No build matches that Roblox still offers." : "";
        _note.Visibility = ready.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _more.Visibility = next < hits.Count ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowTyped()
    {
        _get.Description = "Such as version-c1f9d027352b4852, or a link from RDD.";
        _install.IsEnabled = Builds.FindId(_name.Text) is not null;
    }

    private void InstallTyped()
    {
        if (_job is { } running) { running.Cancel(); return; }
        if (Builds.FindId(_name.Text) is { } id) _ = InstallAsync(id);
    }

    private void Use(string? id)
    {
        Settings.RobloxVersion = id;
        ShowInstalled();
        _default.Description += "\nSave to use it from the next launch.";
        _default.BringIntoView();
    }

    private async Task InstallAsync(string id)
    {
        if (_job is not null) return;
        using var job = _job = new CancellationTokenSource();
        var name = Builds.NumberOf(id);
        void Say(string text) => Dispatcher.BeginInvoke(() => { if (_job == job) _get.Description = text; });
        _install.Content = "Cancel";
        _install.IsEnabled = true;
        _name.IsEnabled = false;
        _get.Description = $"Installing {name}...";
        _get.BringIntoView();
        Refresh();
        string? error = null;
        try
        {
            await Task.Run(async () =>
            {
                if (!await Builds.ExistsAsync(id, job.Token)) throw new InvalidOperationException("Roblox doesn't offer this build. It was deleted, or the name is wrong or not one for Windows.");
                Directory.CreateDirectory(Paths.Versions);
                using var held = await RobloxDeployment.LockAsync(job.Token);
                int last = -1;
                if (!RobloxDeployment.IsInstalled(id))
                    await RobloxDeployment.InstallAsync(Settings.Channel, id, (done, total) =>
                    {
                        int percent = total == 0 ? 0 : (int)(done * 100 / total);
                        if (percent == last) return;
                        last = percent;
                        Say($"Installing {name}: {percent}%");
                    }, job.Token);
                RobloxDeployment.Keep(id);
            });
        }
        catch (OperationCanceledException) when (job.IsCancellationRequested) { error = ""; }
        catch (Exception ex) { Logger.Write(ex, "A build could not be installed"); error = ex.Message; }
        _job = null;
        _install.Content = "Install";
        _name.IsEnabled = true;
        ShowTyped();
        Refresh();
        _get.Description = error is null ? $"{Builds.NumberOf(id)} is installed. Press Make default above to start it from now on."
            : error.Length == 0 ? "Cancelled." : $"Could not install {name}: {error}";
    }

    private async Task RemoveAsync(RobloxBuild b)
    {
        if (_job is not null || !Ui.Confirm($"Remove Roblox {b.Version} from this PC? Your settings and mods stay.")) return;
        try
        {
            using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await Task.Run(async () => { using var held = await RobloxDeployment.LockAsync(wait.Token); RobloxDeployment.Remove(b.Id); });
        }
        catch (OperationCanceledException) { Ui.Warn("Roblox is being installed right now. Try again when that is done."); }
        catch (Exception ex) { Logger.Write(ex, "A build could not be removed"); Ui.Warn(ex.Message); }
        Refresh();
    }

    private void Refresh() { ShowInstalled(); _ = ShowListAsync(); }
}
