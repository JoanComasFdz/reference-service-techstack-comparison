using System.Text;
using PerformanceTester.ApiLoadTesting.K6;

namespace PerformanceTester.ApiLoadTesting;

/// <summary>
/// Reads k6's output as bytes and gives back, as strings, only the lines that may hold a measurement the load test
/// uses: a point of another metric is dropped by its first bytes, before it becomes a string.
/// </summary>
/// <remarks>
/// k6 writes 14 lines per request and the load test reads 2. Reading every line as a string cost about 65 MB of
/// garbage a second at 6,000 requests a second; dropping the 12 as bytes cuts that to about 16 MB, and the tester's
/// CPU by about 2 % of a core. The spans that look at the bytes stay inside <see cref="LineBuffer"/>'s
/// synchronous methods: a span can't live across an <c>await</c> or a <c>yield</c>.
/// </remarks>
internal static class K6OutputLines
{
    /// <summary>
    /// The lines of <paramref name="output"/> that <see cref="K6Output.IsUnusedPoint"/> doesn't drop, without their
    /// line ends, until the stream ends. The last line counts even without a line end.
    /// </summary>
    public static async IAsyncEnumerable<string> ReadAsync(Stream output)
    {
        var buffer = new LineBuffer();
        while (true)
        {
            var space = buffer.GetFreeSpace();
            var read = await output.ReadAsync(space);
            if (read == 0)
            {
                break;
            }

            buffer.MarkFilled(read);
            while (buffer.TakeLine() is { } line)
            {
                yield return line;
            }
        }

        if (buffer.TakeRest() is { } last)
        {
            yield return last;
        }
    }

    /// <summary>
    /// The bytes read and not yet given back as lines: at most one unfinished line between two reads.
    /// </summary>
    internal sealed class LineBuffer
    {
        private const int InitialSize = 64 * 1024;

        private byte[] _bytes = new byte[InitialSize];
        private int _start;
        private int _end;

        /// <summary>Where the next read goes: after the unfinished line, moved to the front. Grows for a longer line.</summary>
        public Memory<byte> GetFreeSpace()
        {
            if (_start > 0)
            {
                _bytes.AsSpan(_start, _end - _start).CopyTo(_bytes);
                _end -= _start;
                _start = 0;
            }

            if (_end == _bytes.Length)
            {
                Array.Resize(ref _bytes, _bytes.Length * 2);
            }

            return _bytes.AsMemory(_end);
        }

        /// <summary>The read put <paramref name="count"/> bytes into <see cref="GetFreeSpace"/>.</summary>
        public void MarkFilled(int count) => _end += count;

        /// <summary>The next complete line to read, skipping the unused points before it; null when none is complete.</summary>
        public string? TakeLine()
        {
            while (_bytes.AsSpan(_start, _end - _start) is var pending && pending.IndexOf((byte)'\n') is var lineEnd and >= 0)
            {
                var line = pending[..lineEnd];
                _start += lineEnd + 1;
                if (!K6Output.IsUnusedPoint(line))
                {
                    return Decode(line);
                }
            }

            return null;
        }

        /// <summary>The line the stream ended in, without a line end; null when there is none or it is an unused point.</summary>
        public string? TakeRest()
        {
            var line = _bytes.AsSpan(_start, _end - _start);
            _start = _end;
            return line.IsEmpty || K6Output.IsUnusedPoint(line) ? null : Decode(line);
        }

        private static string Decode(ReadOnlySpan<byte> line)
        {
            var text = line.EndsWith((byte)'\r') ? line[..^1] : line;
            return Encoding.UTF8.GetString(text);
        }
    }
}
