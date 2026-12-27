# Testing

Test helpers that need no containers, shared by every test project.

- `Cultures.Under(culture, run)` runs code under another culture (`Cultures.German`, `Cultures.Finnish`), to check that text and numbers are written the same way in every culture. Tests use it instead of a hand-written `try`/`finally` around `CultureInfo.CurrentCulture` ([testing rules](../../docs/coding-guidelines/testing-rules.md#rules)).
