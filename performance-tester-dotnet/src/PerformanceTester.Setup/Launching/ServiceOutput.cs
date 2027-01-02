using System.Diagnostics;
using PerformanceTester.Functional;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Setup.Launching;

/// <summary>
/// The log file of one launch: every line the build steps and the service print, on standard output or standard error,
/// in the order they arrive. Also watches the service's lines for its ready line.
/// </summary>
internal sealed class ServiceOutput : IAsyncDisposable
{
    private readonly StreamWriter _writer;
    private readonly Lock _gate = new();
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Option<ReadyLine> _readyLine = new Option<ReadyLine>.None();
    private bool _closed;

    private ServiceOutput(StreamWriter writer) => _writer = writer;

    /// <summary>Completes once a line holding the ready line arrived, after <see cref="WatchFor"/>.</summary>
    public Task Ready => _ready.Task;

    /// <summary>Creates <paramref name="file"/>, and its folder, empty.</summary>
    /// <exception cref="IOException">When it can't be created.</exception>
    /// <exception cref="UnauthorizedAccessException">When it can't be written.</exception>
    public static ServiceOutput Create(ServiceLogFile file)
    {
        var folder = Path.GetDirectoryName(file.Value);
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }

        var writer = new StreamWriter(file.Value, append: false) { AutoFlush = true };
        return new ServiceOutput(writer);
    }

    /// <summary>From now on, a line holding <paramref name="readyLine"/> completes <see cref="Ready"/>.</summary>
    public void WatchFor(ReadyLine readyLine)
    {
        lock (_gate)
        {
            _readyLine = new Option<ReadyLine>.Some(readyLine);
        }
    }

    /// <summary>Writes a line of the tester's own, such as the command about to run.</summary>
    public void Note(string line)
    {
        lock (_gate)
        {
            if (!_closed)
            {
                _writer.WriteLine($"[performance-tester] {line}");
            }
        }
    }

    /// <summary>Sends both of <paramref name="process"/>'s streams here; call before it starts reading them.</summary>
    public void Attach(Process process)
    {
        process.OutputDataReceived += (_, received) => Write(received.Data);
        process.ErrorDataReceived += (_, received) => Write(received.Data);
    }

    private void Write(string? line)
    {
        // null: the stream ended.
        if (line is null)
        {
            return;
        }

        lock (_gate)
        {
            // A line a stopped service printed while the file closed has nowhere to go.
            if (_closed)
            {
                return;
            }

            _writer.WriteLine(line);
            var isReady = _readyLine.Match(some => line.Contains(some.Value.Value, StringComparison.Ordinal), none => false);
            if (isReady)
            {
                _ready.TrySetResult();
            }
        }
    }

    /// <summary>Closes the file; lines that arrive after it are dropped.</summary>
    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            _closed = true;
            _writer.Dispose();
        }

        return ValueTask.CompletedTask;
    }
}
