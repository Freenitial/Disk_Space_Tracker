using System.Buffers;
using System.Text;
using System.Text.Unicode;
using DiskSpaceTracker.Interop;

namespace DiskSpaceTracker.Helpers;

/// <summary>
/// Reads a text file line by line without a string per line. Lines end with \r\n, \n or \r, and a file
/// that ends with one has no empty line after it. The encoding is the byte order mark's (UTF-8, UTF-16,
/// UTF-32); without one, each line is UTF-8, or the system's ANSI code page when it is not valid UTF-8.
/// The program writing the file can keep writing, rename or delete it meanwhile.
/// </summary>
internal sealed class LineReader : IDisposable
{
    private const int BlockSize = 64 * 1024;

    private readonly FileStream _file;

    /// <summary>The text as bytes in UTF-8 (or ANSI): the file itself, or its transcoding.</summary>
    private readonly Stream _source;

    /// <summary>The bytes read and not given yet are those from <see cref="_start"/> to <see cref="_end"/>.</summary>
    private byte[] _bytes = new byte[BlockSize];
    private int _start, _end;
    private bool _endOfFile;

    /// <summary>The last line ended with a \r at the very end of the bytes read: a \n that follows belongs to it.</summary>
    private bool _skipLineFeed;

    private char[] _chars = [];

    /// <param name="path">The file to read.</param>
    /// <param name="lastLines">
    /// When above zero, only that many of the last lines matter: the reading may start further on than the
    /// first line, near the end of a large file.
    /// </param>
    public LineReader(string path, int lastLines = 0)
    {
        _file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, bufferSize: 0);
        try
        {
            var (encoding, markLength) = ReadByteOrderMark();
            _file.Position = lastLines > 0 && encoding is null ? Math.Max(markLength, StartOfLastLines(lastLines)) : markLength;
            _source = encoding is null ? _file : Encoding.CreateTranscodingStream(_file, encoding, Encoding.UTF8);
        }
        catch
        {
            _file.Dispose();
            throw;
        }
    }

    public void Dispose() => _file.Dispose();

    /// <summary>The next line, without its end; false after the last one. It is valid until the next call.</summary>
    public bool TryRead(out ReadOnlySpan<char> line)
    {
        var scanned = 0;
        while (true)
        {
            if (_skipLineFeed && _start < _end)
            {
                if (_bytes[_start] == '\n') _start++;
                _skipLineFeed = false;
            }

            var pending = _bytes.AsSpan(_start, _end - _start);
            var length = pending[scanned..].IndexOfAny((byte)'\r', (byte)'\n');
            if (length >= 0)
            {
                length += scanned;
                _start += length + 1;
                _skipLineFeed = pending[length] == '\r';
                line = Decode(pending[..length]);
                return true;
            }
            if (_endOfFile)
            {
                _start = _end;
                line = Decode(pending);
                return !pending.IsEmpty;
            }
            scanned = pending.Length;
            Fill();
        }
    }

    /// <summary>Read more bytes after the pending ones, in a larger buffer when a line fills it.</summary>
    private void Fill()
    {
        var pending = _end - _start;
        var target = pending > _bytes.Length / 2 ? new byte[checked(_bytes.Length * 2)] : _bytes;
        _bytes.AsSpan(_start, pending).CopyTo(target);
        (_bytes, _start, _end) = (target, 0, pending);

        var read = _source.Read(_bytes, _end, _bytes.Length - _end);
        _end += read;
        _endOfFile = read == 0;
    }

    private ReadOnlySpan<char> Decode(ReadOnlySpan<byte> line)
    {
        // A byte gives one character at most, in UTF-8 as in ANSI.
        if (_chars.Length < line.Length) _chars = new char[Math.Max(line.Length, 2 * _chars.Length)];
        var status = Utf8.ToUtf16(line, _chars, out _, out var length, replaceInvalidSequences: false);
        if (status != OperationStatus.Done) length = AnsiCodePage.Decode(line, _chars);
        return _chars.AsSpan(0, length);
    }

    /// <summary>The encoding a byte order mark announces (null: none, or UTF-8) and the mark's length.</summary>
    private (Encoding? Encoding, int Length) ReadByteOrderMark()
    {
        Span<byte> head = stackalloc byte[4];
        head = head[.._file.ReadAtLeast(head, 4, throwOnEndOfStream: false)];
        if (head.StartsWith<byte>([0xEF, 0xBB, 0xBF])) return (null, 3);
        if (head.StartsWith<byte>([0xFF, 0xFE, 0, 0])) return (Encoding.UTF32, 4);
        if (head.StartsWith<byte>([0, 0, 0xFE, 0xFF])) return (new UTF32Encoding(bigEndian: true, byteOrderMark: true), 4);
        if (head.StartsWith<byte>([0xFF, 0xFE])) return (Encoding.Unicode, 2);
        if (head.StartsWith<byte>([0xFE, 0xFF])) return (Encoding.BigEndianUnicode, 2);
        return (null, 0);
    }

    /// <summary>
    /// Where to start reading to have the last <paramref name="count"/> lines at least: just after the
    /// (count + 1)-th \n from the end, one more than the lines since the file may end with one.
    /// </summary>
    private long StartOfLastLines(int count)
    {
        for (var position = _file.Length; position > 0;)
        {
            var size = (int)Math.Min(BlockSize, position);
            position -= size;
            _file.Position = position;
            var block = _bytes.AsSpan(0, _file.ReadAtLeast(_bytes.AsSpan(0, size), size, throwOnEndOfStream: false));
            while (block.LastIndexOf((byte)'\n') is var at and >= 0)
            {
                if (count-- == 0) return position + at + 1;
                block = block[..at];
            }
        }
        return 0;
    }
}
