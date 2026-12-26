# Coding guidelines

How code in performance-tester-dotnet is written. All are requirements.

| File | What it is | Edit it? |
|---|---|---|
| [coding-rules-csharp.md](coding-rules-csharp.md) | The baseline: the C# rules of the [Coding Playbook, Chapter 2](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/README.md), with a few from Chapters 3, 4 and 6, copied unchanged. | No. Replace it with a newer copy from the playbook. |
| [architecture.md](architecture.md) | Slices, what may reference what, shell / pure / data, files and folders. | Yes. |
| [project-rules.md](project-rules.md) | What the project adds to the baseline, its exceptions, and what the build checks. | Yes. |
| [testing-rules.md](testing-rules.md) | How tests are written, and how they run (containers, isolation, golden files). | Yes. |

The end-to-end scenarios add [their own rules](../../src/PerformanceTester.Cli.E2E/E2E-TEST-CODE-RULES.md).
