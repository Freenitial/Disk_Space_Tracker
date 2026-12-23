using System.Runtime.InteropServices;

namespace DiskSpaceTracker.Services;

/// <summary>Plays the notification sound that ships with Windows, without waiting for its end.</summary>
public sealed partial class WindowsNotificationSoundService : INotificationSoundService
{
    private static readonly string Sound = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media", "notify.wav");

    private const uint SND_ASYNC = 0x00000001;
    private const uint SND_NODEFAULT = 0x00000002;
    private const uint SND_FILENAME = 0x00020000;

    [LibraryImport("winmm.dll", EntryPoint = "PlaySoundW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PlaySound(string sound, nint module, uint flags);

    // A missing file is silent (SND_NODEFAULT).
    public void PlayNotification() => PlaySound(Sound, 0, SND_ASYNC | SND_FILENAME | SND_NODEFAULT);
}
