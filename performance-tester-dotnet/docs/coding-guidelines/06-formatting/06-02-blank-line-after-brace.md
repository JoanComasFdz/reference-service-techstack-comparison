# 06-02. Blank Line After Closing Brace

Every closing brace `}` must be followed by a blank line, **except** when the next line is:

- Another closing brace `}`
- An `else`, `catch`, or `finally` keyword (continuation of the same statement)

This gives each block visual breathing room and makes the code scannable.

```csharp
// ✅ Good - blank line after each block
if (_request.Task.IsCompleted)
{
    _logger.LogWarning("Monitoring already active for process {ProcessId}", processId);
    return;
}

var requested = new ProcessMonitorProgress.MonitoringRequested(processId);
reportProgress(requested);

try
{
    var process = OpenProcess(request.ProcessId);
    await process.Match(
        some => SampleAsync(some.Value, request, stoppingToken),
        none => ReportProcessNotFound(request));
}
catch (Exception ex)
{
    _logger.LogError(ex, "ProcessMonitor failed");
    throw;
}
finally
{
    _firstSample.TrySetResult();
}

// ❌ Avoid - no blank line after closing brace
if (_request.Task.IsCompleted)
{
    return;
}
var requested = new ProcessMonitorProgress.MonitoringRequested(processId);
```

The blank line goes after the block, not inside a group of named values: a value and the line that uses it stay together (see [Arguments](../project-rules.md#arguments)).

**Not enforced by `.editorconfig`** (no built-in rule). Enforced by convention and code review. `StyleCop.Analyzers` is already referenced (for one type per file); turning on its rule `SA1513` in `src/StyleCop.globalconfig` would enforce this at build time.
