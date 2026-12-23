using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DiskSpaceTracker.Interop;

/// <summary>
/// The read and write counters Windows keeps for each volume (IOCTL_DISK_PERFORMANCE), the ones the
/// Performance Monitor shows. The volume is opened without any access right, which no privilege is
/// needed for, and closed at once: nothing keeps it from being ejected.
/// </summary>
internal static partial class DiskCounters
{
    private const uint FILE_SHARE_READ_WRITE = 3;
    private const uint OPEN_EXISTING = 3;
    private const uint IOCTL_DISK_PERFORMANCE = 0x00070020;

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct DISK_PERFORMANCE
    {
        public long BytesRead;
        public long BytesWritten;
        public long ReadTime;
        public long WriteTime;
        public long IdleTime;
        public uint ReadCount;
        public uint WriteCount;
        public uint QueueDepth;
        public uint SplitCount;
        public long QueryTime;
        public uint StorageDeviceNumber;
        public fixed char StorageManagerName[8];
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool DeviceIoControl(SafeFileHandle device, uint code, void* input, uint inputSize, void* output, uint outputSize, out uint returned, nint overlapped);

    /// <summary>
    /// The bytes read from and written to a volume ("C:") up to now; null when the drive has no counters
    /// (some virtual ones) or is gone.
    /// </summary>
    public static unsafe (long Read, long Written)? Read(string drive)
    {
        using var volume = CreateFile($@"\\.\{drive}", 0, FILE_SHARE_READ_WRITE, 0, OPEN_EXISTING, 0, 0);
        if (volume.IsInvalid) return null;

        DISK_PERFORMANCE counters;
        return DeviceIoControl(volume, IOCTL_DISK_PERFORMANCE, null, 0, &counters, (uint)sizeof(DISK_PERFORMANCE), out _, 0)
            ? (counters.BytesRead, counters.BytesWritten)
            : null;
    }
}
