using System.Runtime.InteropServices;

namespace DiskSpaceTracker.Interop;

/// <summary>
/// Text in the system's ANSI code page (Windows-1252 in Western Europe), as older programs write it.
/// Windows does the conversion: the code page tables of .NET would have to be carried along.
/// </summary>
internal static partial class AnsiCodePage
{
    private const uint CP_ACP = 0;

    [LibraryImport("kernel32.dll")]
    private static unsafe partial int MultiByteToWideChar(uint codePage, uint flags, byte* bytes, int byteCount, char* chars, int charCount);

    /// <summary>Decode <paramref name="bytes"/> into <paramref name="chars"/> (at least as long: a byte
    /// gives one character at most) and give the number of characters written.</summary>
    public static unsafe int Decode(ReadOnlySpan<byte> bytes, Span<char> chars)
    {
        if (bytes.IsEmpty) return 0;
        fixed (byte* from = bytes)
        fixed (char* to = chars)
        {
            return MultiByteToWideChar(CP_ACP, 0, from, bytes.Length, to, chars.Length);
        }
    }
}
