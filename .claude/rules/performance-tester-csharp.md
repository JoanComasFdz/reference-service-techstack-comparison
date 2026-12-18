---
paths:
  - "performance-tester-dotnet/src/**/*.cs"
---

Rules from `performance-tester-dotnet/docs/coding-guidelines/project-rules.md` that no analyzer checks:

- A slice exposes one public concrete class, registered by its `AddXxx()` method; add an interface only when there are several implementations, never to mock.
- Data-collection slices never reference each other; they may use `Functional` and `Infrastructure`'s shared value objects.
- Put a blank line after every `}` except before another `}`, `else`, `catch` or `finally`.
- Wrap parameters all or nothing: all on one line, or one per line.
- Keep an expression body on the same line as `=>`.
- Timestamps are UTC: report file names, JSON `test_date`, log lines.
- Format numbers and dates in log lines, console output and reports with `CultureInfo.InvariantCulture`.
