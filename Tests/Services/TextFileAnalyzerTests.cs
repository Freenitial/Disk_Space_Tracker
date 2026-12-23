using System.Text;
using DiskSpaceTracker.Models;
using DiskSpaceTracker.Services;
using FluentAssertions;
using Xunit;

namespace DiskSpaceTracker.Tests.Services;

/// <summary>Real files: which lines are looked at, from the start and from the end, and how they compare.</summary>
public sealed class TextFileAnalyzerTests : IDisposable
{
    private readonly string _dir;
    private readonly TextFileAnalyzer _sut = new();

    public TextFileAnalyzerTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "dst_tfa_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* best effort */ }
    }

    private string WriteUtf8(string content, bool bom = false)
    {
        var path = Path.Combine(_dir, "u8_" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: bom));
        return path;
    }

    private string WriteUtf16(string content)
    {
        var path = Path.Combine(_dir, "u16_" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllText(path, content, Encoding.Unicode);
        return path;
    }

    // ---- Lines counted from the end: a line end that closes the file is not a line more ----

    [Fact]
    public void LastLines_OfAFileThatEndsWithALineEnd()
    {
        var f = WriteUtf8("a\nb\nc\n");
        _sut.Test(f, "c", "-1", ComparisonOperator.Equal).Should().BeTrue();
        _sut.Test(f, "", "-1", ComparisonOperator.Equal).Should().BeFalse();
        _sut.Test(f, "b", "-2", ComparisonOperator.Equal).Should().BeTrue();
        _sut.Test(f, "a", "-3", ComparisonOperator.Equal).Should().BeTrue();
    }

    [Fact]
    public void LastLines_OfAFileThatDoesNot()
    {
        var f = WriteUtf8("a\nb\nc");
        _sut.Test(f, "c", "-1", ComparisonOperator.Equal).Should().BeTrue();
        _sut.Test(f, "b", "-2", ComparisonOperator.Equal).Should().BeTrue();
    }

    [Fact]
    public void LastLines_WithTheLineEndsOfWindows()
    {
        var f = WriteUtf8("a\r\nb\r\nc\r\n");
        _sut.Test(f, "c", "-1", ComparisonOperator.Equal).Should().BeTrue();
        _sut.Test(f, "b", "-2", ComparisonOperator.Equal).Should().BeTrue();
    }

    [Fact]
    public void ARangeOfLastLines()
    {
        var f = WriteUtf8("a\nb\nc\nd\n");
        _sut.Test(f, "d", "-1:-2", ComparisonOperator.Equal).Should().BeTrue();
        _sut.Test(f, "c", "-1:-2", ComparisonOperator.Equal).Should().BeTrue();
        _sut.Test(f, "b", "-1:-2", ComparisonOperator.Equal).Should().BeFalse(); // only last 2
    }

    // A UTF-8 file is read from near its end, a UTF-16 one from its start: the last line is the same.
    [Fact]
    public void LastLines_AreTheSameInUtf8AndUtf16()
    {
        const string content = "alpha\nbeta\ngamma\n";
        var u8 = WriteUtf8(content);
        var u16 = WriteUtf16(content);
        foreach (var (needle, expected) in new[] { ("gamma", true), ("beta", false) })
        {
            _sut.Test(u8, needle, "-1", ComparisonOperator.Equal).Should().Be(expected);
            _sut.Test(u16, needle, "-1", ComparisonOperator.Equal).Should().Be(expected);
        }
    }

    // ---- Lines counted from the start, and every line ----

    [Fact]
    public void PositiveSelectors()
    {
        var f = WriteUtf8("a\nb\nc\n");
        _sut.Test(f, "a", "1", ComparisonOperator.Equal).Should().BeTrue();
        _sut.Test(f, "b", "2", ComparisonOperator.Equal).Should().BeTrue();
        _sut.Test(f, "b", "1:2", ComparisonOperator.Equal).Should().BeTrue();
    }

    [Fact]
    public void AnySelector_AndOperators()
    {
        var f = WriteUtf8("hello world\nfoo bar\n");
        _sut.Test(f, "world", "any", ComparisonOperator.Contains).Should().BeTrue();
        _sut.Test(f, "foo", "any", ComparisonOperator.StartsWith).Should().BeTrue();
        _sut.Test(f, "bar", "any", ComparisonOperator.EndsWith).Should().BeTrue();
        _sut.Test(f, "zzz", "any", ComparisonOperator.Contains).Should().BeFalse();
    }

    [Fact]
    public void NonexistentFile_ReturnsFalse() =>
        _sut.Test(Path.Combine(_dir, "does-not-exist.txt"), "x", "1", ComparisonOperator.Equal).Should().BeFalse();

    // Positive lines only, none open-ended: the file is not read past the last one (a lock on the rest
    // would make any read of it fail, and the condition false).
    [Fact]
    public void PositiveLines_AreNotReadPast()
    {
        var f = WriteUtf8("first\nsecond\n" + new string('x', 200_000) + "\n");
        using var held = new FileStream(f, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        held.Lock(100_000, 100_000);
        _sut.Test(f, "zzz", "1:2", ComparisonOperator.NotContains).Should().BeTrue();
        _sut.Test(f, "second", "2", ComparisonOperator.Equal).Should().BeTrue();
        _sut.Test(f, "zzz", "3", ComparisonOperator.NotContains).Should().BeFalse("line 3 cannot be read");
    }

    private string WriteBytes(params byte[] content)
    {
        var path = Path.Combine(_dir, "b_" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllBytes(path, content);
        return path;
    }

    // Without a byte order mark, a line that is not valid UTF-8 is in the system's ANSI code page (the
    // characters here are the same in every Western one); the other lines stay UTF-8.
    [Fact]
    public void AnsiLines_AreReadInTheCodePageOfTheSystem()
    {
        var chars = new char[4];
        Interop.AnsiCodePage.Decode([0xE9], chars);
        if (chars[0] != 'é') return; // not a Western system

        var f = WriteBytes([.. "Installation termin"u8, 0xE9, (byte)'e', (byte)'\r', (byte)'\n', .. "déjà vu"u8, (byte)'\n', 0xE9, 0xE0]);
        _sut.Test(f, "installation terminÉe", "1", ComparisonOperator.Equal).Should().BeTrue();
        _sut.Test(f, "DÉJÀ VU", "2", ComparisonOperator.Equal).Should().BeTrue();
        _sut.Test(f, "éà", "-1", ComparisonOperator.Equal).Should().BeTrue();
    }

    public static TheoryData<string, Encoding> Encodings => new()
    {
        { "UTF-8 with a mark", new UTF8Encoding(true) },
        { "UTF-8", new UTF8Encoding(false) },
        { "UTF-16 LE", Encoding.Unicode },
        { "UTF-16 BE", Encoding.BigEndianUnicode },
        { "UTF-32 LE", Encoding.UTF32 },
        { "UTF-32 BE", new UTF32Encoding(true, true) },
    };

    // Each encoding, from the start and from the end (the mark is not part of the first line).
    [Theory]
    [MemberData(nameof(Encodings))]
    public void EveryMarkedEncoding_IsRead(string name, Encoding encoding)
    {
        var f = Path.Combine(_dir, "encoded.txt");
        File.WriteAllText(f, "première\r\n日本語 😀\nfin", encoding);
        _sut.Test(f, "PREMIÈRE", "1", ComparisonOperator.Equal).Should().BeTrue(name);
        _sut.Test(f, "PREMIÈRE", "-3", ComparisonOperator.Equal).Should().BeTrue(name);
        _sut.Test(f, "日本語 😀", "-2", ComparisonOperator.Equal).Should().BeTrue(name);
        _sut.Test(f, "fin", "-1", ComparisonOperator.Equal).Should().BeTrue(name);
    }

    // The three line ends, a \r\n cut by the end of a block (64 KB), and lines longer than a block: each
    // line is where File.ReadAllLines puts it.
    [Theory]
    [InlineData(65_534)]
    [InlineData(65_535)]
    [InlineData(65_536)]
    [InlineData(200_000)]
    public void LinesAcrossBlocks_AreCutAsAnyReaderCutsThem(int length)
    {
        var f = WriteUtf8("a\r" + new string('x', length - 2) + "\r\nafter\r\r\n\nlast\r\n");
        var lines = File.ReadAllLines(f);
        for (var i = 1; i <= lines.Length; i++)
        {
            _sut.Test(f, lines[i - 1], $"{i}", ComparisonOperator.Equal).Should().BeTrue($"line {i}");
            _sut.Test(f, lines[i - 1], $"-{lines.Length + 1 - i}", ComparisonOperator.Equal).Should().BeTrue($"line {i} from the end");
        }
        _sut.Test(f, "zzz", $"{lines.Length + 1}", ComparisonOperator.NotEqual).Should().BeTrue("there is no such line");
        _sut.Test(f, "", $"{lines.Length + 1}", ComparisonOperator.Contains).Should().BeFalse("there is no such line");
    }

    // Any file, selection and operator: the same answer as comparing the chosen lines one by one.
    [Fact]
    public void AnySelection_AgreesWithComparingLineByLine()
    {
        var random = new Random(20261223);
        string[] words = ["a", "B", "ab", "", " ", "b a", "é"];
        string[] ends = ["\n", "\r\n", "\r"];
        for (var round = 0; round < 400; round++)
        {
            var count = random.Next(0, 9);
            var content = new StringBuilder();
            for (var i = 0; i < count; i++) content.Append(words[random.Next(words.Length)]).Append(ends[random.Next(3)]);
            if (random.Next(2) == 0) content.Append(words[random.Next(words.Length)]);
            var f = WriteUtf8(content.ToString(), bom: random.Next(2) == 0);
            var lines = File.ReadAllLines(f);

            int Bound() => random.Next(1, 8) * (random.Next(2) == 0 ? 1 : -1);
            var (from, to) = (Bound(), Bound());
            var (selection, chosen) = random.Next(3) switch
            {
                0 => ($"{from}", lines.Where((_, i) => i + 1 == from || i - lines.Length == from)),
                1 => ($"{from},{to}", lines.Where((_, i) => i + 1 == from || i - lines.Length == from || i + 1 == to || i - lines.Length == to)),
                _ when from * to > 0 => ($"{from}:{to}", lines.Where((_, i) =>
                {
                    var at = from > 0 ? i + 1 : i - lines.Length;
                    return at >= Math.Min(from, to) && at <= Math.Max(from, to);
                })),
                _ => ($"{from}:{to}", lines.Where((_, i) => i + 1 >= Math.Max(from, to) || i - lines.Length >= Math.Min(from, to))),
            };
            var word = words[random.Next(words.Length)];
            bool Any(Func<string, string, bool> compare, bool trimWord = false) =>
                chosen.Any(line => compare(line.TrimEnd().ToUpperInvariant(), (trimWord ? word.TrimEnd() : word).ToUpperInvariant()));
            var because = $"{selection} of {content} against '{word}'";
            _sut.Test(f, word, selection, ComparisonOperator.Equal).Should().Be(Any(string.Equals, true), because);
            _sut.Test(f, word, selection, ComparisonOperator.NotEqual).Should().Be(!Any(string.Equals, true), because);
            _sut.Test(f, word, selection, ComparisonOperator.Contains).Should().Be(Any(static (l, w) => l.Contains(w)), because);
            _sut.Test(f, word, selection, ComparisonOperator.StartsWith).Should().Be(Any(static (l, w) => l.StartsWith(w, StringComparison.Ordinal)), because);
            _sut.Test(f, word, selection, ComparisonOperator.EndsWith).Should().Be(Any(static (l, w) => l.EndsWith(w, StringComparison.Ordinal), true), because);
            File.Delete(f);
        }
    }

    // File locked opens a file with no sharing, for an instant: a reading waits for it rather than being refused
    // the file, but not for another reading.
    [Fact]
    public async Task AReading_WaitsForFileLocked_NotForAnotherReading()
    {
        var f = WriteUtf8("text");
        bool Read() => _sut.Test(f, "text", "any", ComparisonOperator.Equal);
        using (FileTurns.Take(f, alone: false)) Read().Should().BeTrue();

        Task<bool> reading;
        using (FileTurns.Take(f, alone: true))
        using (new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            reading = Task.Run(Read);
            (await Task.WhenAny(reading, Task.Delay(200))).Should().NotBe(reading);
        }
        (await reading).Should().BeTrue();
    }
}
