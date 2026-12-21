using System.IO.MemoryMappedFiles;
using System.Text;

namespace Mimistrap.Core;

/// <summary>A short text one Blimpstrap window shows to the others. It is gone as soon as its process is, even after a crash.</summary>
public sealed class Beacon(string name) : IDisposable
{
    /// <summary>Held by the settings window: the page that is open.</summary>
    public const string Editing = "Blimpstrap_Editing";
    /// <summary>Held by the launcher that shows Roblox on Discord.</summary>
    public const string Playing = "Blimpstrap_Playing";
    private const int Size = 512;

    private readonly MemoryMappedFile _file = MemoryMappedFile.CreateOrOpen(name, Size);

    public void Set(string text)
    {
        var bytes = new byte[Size];
        Encoding.Unicode.GetBytes(text.AsSpan(0, Math.Min(text.Length, Size / 2 - 1)), bytes);
        using var view = _file.CreateViewAccessor();
        view.WriteArray(0, bytes, 0, Size);
    }

    /// <summary>Null when nobody holds it.</summary>
    public static string? Read(string name)
    {
        try
        {
            using var file = MemoryMappedFile.OpenExisting(name, MemoryMappedFileRights.Read);
            using var view = file.CreateViewAccessor(0, Size, MemoryMappedFileAccess.Read);
            var bytes = new byte[Size];
            view.ReadArray(0, bytes, 0, Size);
            return Encoding.Unicode.GetString(bytes).TrimEnd('\0');
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    public void Dispose() => _file.Dispose();
}
