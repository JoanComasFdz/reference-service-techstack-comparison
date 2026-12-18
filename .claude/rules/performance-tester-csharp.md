---
paths:
  - "performance-tester-dotnet/src/**/*.cs"
---

Rules from `performance-tester-dotnet/docs/coding-guidelines/` that no analyzer checks:

- A slice exposes one public concrete class, registered by its `AddXxx()` method; add an interface only when there are several implementations, never to mock.
- Data-collection slices never reference each other; they may use `Functional` and `Infrastructure`'s shared value objects.
- Put a blank line after every `}` except before another `}`, `else`, `catch` or `finally`.
- Wrap parameters all or nothing: all on one line, or one per line.
- Keep an expression body on the same line as `=>`.
- SA1649 skips `partial` types (Dunet unions, `[GeneratedRegex]` classes): name those files after their type yourself.
- Timestamps are UTC: report file names, JSON `test_date`, log lines.
- Format log lines and messages with `CultureInfo.InvariantCulture`.
