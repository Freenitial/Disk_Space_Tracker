namespace DiskSpaceTracker.Services;

/// <summary>Plays the "Bip" notification sound (C:\Windows\Media\notify.wav) on demand.</summary>
public interface INotificationSoundService
{
    /// <summary>Start the notification sound and return at once (it plays asynchronously).</summary>
    void PlayNotification();
}
