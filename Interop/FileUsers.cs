using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace DiskSpaceTracker.Interop;

/// <summary>
/// The processes using a file, as Windows lists them (<c>NtQueryInformationFile</c>,
/// <c>FileProcessIdsUsingFileInformation</c>). A running program or a loaded library holds no handle
/// on its file (Windows maps it), so an exclusive open does not meet it; this list has it, even in a
/// folder the user may not write to (Program Files, Windows). The file is opened for its attributes
/// only, which no sharing mode refuses.
/// </summary>
[SupportedOSPlatform("windows")]
internal static partial class FileUsers
{
    private const uint FILE_READ_ATTRIBUTES = 0x80;
    private const uint FILE_SHARE_READ_WRITE_DELETE = 7;
    private const uint OPEN_EXISTING = 3;
    private const int FileProcessIdsUsingFileInformation = 47;
    private const int STATUS_INFO_LENGTH_MISMATCH = unchecked((int)0xC0000004);
    private const int STATUS_BUFFER_OVERFLOW = unchecked((int)0x80000005);

    [StructLayout(LayoutKind.Sequential)]
    private struct IO_STATUS_BLOCK
    {
        public nint Status;
        public nint Information;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [LibraryImport("ntdll.dll")]
    private static unsafe partial int NtQueryInformationFile(SafeFileHandle file, out IO_STATUS_BLOCK status, void* info, uint length, int infoClass);

    /// <summary>
    /// Whether a process other than this one uses the file; null when Windows cannot tell (the file
    /// cannot be opened, the file system does not answer).
    /// </summary>
    public static unsafe bool? AnyOther(string path)
    {
        using var handle = CreateFile(path, FILE_READ_ATTRIBUTES, FILE_SHARE_READ_WRITE_DELETE, 0, OPEN_EXISTING, 0, 0);
        if (handle.IsInvalid) return null;

        var self = (nuint)Environment.ProcessId;
        for (var size = 4096; size <= 1 << 22; size *= 4)
        {
            var buffer = new byte[size];
            fixed (byte* start = buffer)
            {
                var status = NtQueryInformationFile(handle, out _, start, (uint)size, FileProcessIdsUsingFileInformation);
                if (status is STATUS_INFO_LENGTH_MISMATCH or STATUS_BUFFER_OVERFLOW) continue;
                if (status < 0) return null;

                // FILE_PROCESS_IDS_USING_FILE_INFORMATION: a ULONG count, then the ids (ULONG_PTR, aligned).
                var count = *(uint*)start;
                var ids = (nuint*)(start + IntPtr.Size);
                var room = (size - IntPtr.Size) / IntPtr.Size;
                for (var i = 0; i < count && i < room; i++)
                {
                    if (ids[i] != self) return true;
                }
                return false;
            }
        }
        return null;
    }
}
