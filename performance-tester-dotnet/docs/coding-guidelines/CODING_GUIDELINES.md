# Coding guidelines

How code in performance-tester-dotnet is written. All are requirements.

| File | What it is | Edit it? |
|---|---|---|
| [coding-rules-csharp.md](coding-rules-csharp.md) | The baseline: the C# rules of the [Coding Playbook, Chapter 2](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/README.md), with a few from Chapters 3, 4 and 6, copied unchanged from Playbook commit [`d80378a`](https://github.com/JoanComasFdz/coding-playbook/blob/d80378a1212e974627e882f7a0f102e14d6b2f36/book/chapter2/coding-rules-csharp.md) (27 Dec 2026). | No. A newer copy is taken only when Joan decides to; the PR that takes it updates the commit here and the code it affects. Until then the code is checked against this copy, not against the Playbook's latest wording. |
| [architecture.md](architecture.md) | Slices, what may reference what, shell / pure / data, files and folders. | Yes. |
| [project-rules.md](project-rules.md) | What the project adds to the baseline, its exceptions, and what the build checks. | Yes. |
| [testing-rules.md](testing-rules.md) | How tests are written, and how they run (containers, isolation, golden files). | Yes. |
| [rule-checks.md](rule-checks.md) | Not a rule file: each rule with how it is checked, the check it could get and what that finds, and the status of that work. | Yes, as checks are decided and added. |

The end-to-end scenarios add [their own rules](../../src/PerformanceTester.Cli.E2E/E2E-TEST-CODE-RULES.md).
