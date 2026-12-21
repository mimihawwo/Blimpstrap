namespace Mimistrap.Core;

/// <summary>
/// Roblox allows one window by owning a named object. Whoever owns it first decides, so holding it here before Roblox
/// starts lets every window open. Must be created and disposed on the same thread.
/// </summary>
public sealed class MultiInstance : IDisposable
{
    private static readonly string[] Names = { "ROBLOX_singletonMutex", "ROBLOX_singletonEvent" };
    private readonly List<(Mutex Mutex, bool Owned)> _held = new();

    private MultiInstance() { }

    /// <summary>Null when a Roblox window that was started another way already owns it.</summary>
    public static MultiInstance? TryHold(IEnumerable<string>? names = null)
    {
        var held = new MultiInstance();
        try
        {
            foreach (var name in names ?? Names)
            {
                var m = new Mutex(false, name);
                bool owned;
                try { owned = m.WaitOne(0); } catch (AbandonedMutexException) { owned = true; }
                held._held.Add((m, owned)); // not owned: another launcher window of ours or Roblox has it
            }
            return held;
        }
        catch (Exception ex) when (ex is WaitHandleCannotBeOpenedException or UnauthorizedAccessException)
        {
            Logger.Write("Roblox already owns its single window lock");
            held.Dispose();
            return null;
        }
    }

    public void Dispose()
    {
        foreach (var (m, owned) in _held)
        {
            if (owned) try { m.ReleaseMutex(); } catch (ApplicationException) { }
            m.Dispose();
        }
        _held.Clear();
    }
}
