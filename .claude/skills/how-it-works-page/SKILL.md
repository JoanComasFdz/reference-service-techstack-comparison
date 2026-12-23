---
name: how-it-works-page
description: Write or update a slice's how-it-works.html page in performance-tester-dotnet, and its light/dark previews.
---

# A slice's how-it-works page

Each slice of `performance-tester-dotnet` has a `how-it-works.html` in its project folder, linked from the slice's README. ProcessMonitoring's (`performance-tester-dotnet/src/PerformanceTester.ProcessMonitoring/how-it-works.html`) is the reference example. A change to a slice's behaviour or structure updates its page in the same PR.

- **It explains the slice to someone who hasn't read the code,** with these parts where the slice has them:
  - **The big picture:** the slice's types and what flows between them, coloured by role (shell, pure function, data, outside system).
  - **The lifecycle,** or the state machine if there is one, with its transitions.
  - **One unit of work as gather, decide, act:** what the shell reads, which pure functions decide, and what it then does.
  - **The main pure functions,** made interactive where that helps (a calculator, a step-through of the rules).
  - **What the slice reports:** its events or progress union, case by case.
  - **The files,** each with its role.
- **Animate what moves:** data flowing, state changes, a loop running. Animations are simulations written in the page, and the page says so.
- **One self-contained file:** no external scripts, styles, fonts or CDNs. It works in light and dark mode and respects `prefers-reduced-motion`.
- **Check it in a browser** before committing: no console errors, every control works, nothing overlaps.
- **It is published, with a preview.** A push to `main` publishes every page to [GitHub Pages](https://joancomasfdz.github.io/reference-service-techstack-comparison/) (`.github/workflows/how-it-works-pages.yml`), at `/<Slice>/`. The README shows the page's first diagram near its top, as `how-it-works-preview-light.webp` and `how-it-works-preview-dark.webp` next to the page, linked to the published page. When that diagram changes, regenerate them: `node scripts/tools/docs/generate-previews.js <Slice>` from the repository root.
