namespace Mimistrap.Core;

/// <summary>
/// Lets several Roblox windows stay open by holding the named mutex that Roblox uses to allow one client.
/// It must be held by a process that outlives the clients, so the launcher stays until the last one closes.
/// </summary>
public sealed class MultiInstance : IDisposable
{
    private readonly Mutex _mutex;
    private MultiInstance(Mutex mutex) => _mutex = mutex;

    public static MultiInstance? Acquire(bool clientAlreadyRunning)
    {
        var mutex = new Mutex(false, "ROBLOX_singletonMutex", out var created);
        if (!created && clientAlreadyRunning) Logger.Write("[WARN] The single-client mutex already existed before this launch");
        // An open handle is enough to keep the name alive. Ownership is not needed.
        return new MultiInstance(mutex);
    }

    public void Dispose() => _mutex.Dispose();
}
