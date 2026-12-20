---
paths:
  - "performance-tester-dotnet/src/**/*.cs"
---

Rules from `performance-tester-dotnet/docs/coding-guidelines/project-rules.md` that no analyzer checks:

- A slice exposes public concrete classes, one per job (most have one), registered by its `AddXxx()` method; add an interface only when there are several implementations, never to mock.
- Public members of the data-collection slices and Infrastructure need XML doc comments (CS1591 fails their build).
- Data-collection slices never reference each other; they may use `Functional` and `Infrastructure`'s shared value objects.
- Put a blank line after every `}` except before another `}`, `else`, `catch` or `finally`.
- Wrap parameters all or nothing: all on one line, or one per line.
- Keep an expression body on the same line as `=>`.
- Report file names and JSON `test_date` are UTC; log lines use local time.
- Format numbers and dates in log lines, console output and reports with `CultureInfo.InvariantCulture`.
