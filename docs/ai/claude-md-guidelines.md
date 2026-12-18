# CLAUDE.md guidelines

Read this before creating, editing, reviewing or pruning any CLAUDE.md, CLAUDE.local.md, AGENTS.md or `.claude/rules/` file.

<!-- Sources: code.claude.com/docs/en/best-practices, /memory (checked Dec 2026);
     Lydia Hallie, "Rethinking Claude Code Best Practices" (AI Engineer, Nov 2026);
     Gloaguen et al., arXiv:2602.11988. Re-check after each model generation. -->

## Premise

CLAUDE.md is context, not configuration. It loads into every session and competes for attention on every task. The model reads it and decides; nothing enforces it. Current models read the repo well and follow plain instructions literally, so the file should shrink, not grow, as models improve.

## The test for every line

Ask, in order:

1. Could Claude find this by reading the code, and would it actually look? If both yes, cut.
2. Without this line, would Claude write different code, run a different command, or make a different assumption? If no, cut.
3. Does it apply to every task in the repo? If not, move it (see Routing).
4. Must it hold with zero exceptions? If so, it is not a CLAUDE.md line; make it a hook or deny rule.

## Keep

- Exact commands to verify work: build, test, single-test-file, typecheck, lint. This is the highest-value content.
- Non-default tooling choices ("pnpm, not npm"; "uv, not pip"). Naming the tool measurably changes behaviour.
- Places where the code misleads: a pattern used everywhere that new code must not copy; a directory that looks dead but is live (e.g. consumed by something outside the repo).
- Decisions not recorded in the repo: chosen error helper, deploy path, what needs migration review.
- Environment gotchas: required env vars, services that must be running, setup steps for a fresh worktree.
- Anything Claude has had to be corrected on twice.

## Cut

- Stack, dependency lists, directory trees, architecture overviews. Claude reads manifests and the tree. Research found overviews do not help agents find files faster.
- General engineering advice: "write clean code", SOLID, DRY, "add tests", "handle errors". Claude already does this.
- Formatting and style already enforced by a formatter, linter or analyzer config.
- Pasted API docs, READMEs, changelogs, history, rationale essays. Link with a path in backticks if needed at all.
- Aspirational rules the team does not actually follow.
- Volatile data: versions, URLs, ticket numbers, anything that changes weekly. Stale lines are worse than none.
- Secrets, tokens, connection strings. Never.
- Vague lines that cannot be verified ("keep files organized"). Rewrite as concrete ("API handlers live in `src/api/handlers/`") or cut.

## Outdated patterns to remove (written for older models)

- Emphasis: IMPORTANT, MUST, NEVER in caps, bold warnings, repeated reminders. Current models over-apply emphasised rules, causing extra tool calls and detours. State the rule once, plainly. If it still gets missed, the file is too long or the rule belongs in a hook.
- Reasoning nudges: "think hard", "think step by step", "be thorough", "ultrathink" as a standing rule. Effort level controls this.
- Persistence nudges: "keep going until done", "don't be lazy", "don't stop early". These cause over-work. Give a check to pass instead (a test command, or a Stop hook).
- "Use subagents to save context". Context is rarely the constraint now; delegation is Claude's call.
- Instructions to read another file ("read AGENTS.md first"). Use an `@AGENTS.md` import, or rely on Claude Code reading AGENTS.md directly.
- Workarounds for a specific past model failure that you cannot reproduce today.

## Routing: where content belongs instead

| Content | Destination |
|---|---|
| Rule with zero exceptions (never edit `generated/`, always format after edit) | Hook in `.claude/settings.json` (`PreToolUse` / `PostToolUse`, exit code 2 blocks) |
| Files or commands Claude must never touch | `permissions.deny` in settings |
| "Done means tests pass" enforcement | `Stop` hook; keep only the command itself in CLAUDE.md |
| Rule for one part of the codebase | `.claude/rules/<topic>.md` with `paths:` frontmatter, or a nested `<subdir>/CLAUDE.md` |
| Multi-step procedure (release, migration, incident) | Skill in `.claude/skills/<name>/SKILL.md`; add `disable-model-invocation: true` if it has side effects |
| Personal preference for this repo | `CLAUDE.local.md` (gitignored) |
| Personal preference for all repos | `~/.claude/CLAUDE.md` or `~/.claude/rules/` |
| Note for human maintainers | Block-level HTML comment `<!-- ... -->`; stripped before Claude sees it |
| Instructions shared with other agents | `AGENTS.md`; CLAUDE.md contains `@AGENTS.md` plus Claude-specific lines only |

## Mechanics to respect

- Target under 200 lines per file. Aim much lower; 30–60 is common for good files.
- `@path` imports organise content but do not reduce context cost; imported files load with the parent. Wrap a path in backticks to mention it without importing.
- All discovered CLAUDE.md files concatenate. Contradictions between root, nested, rules and user files make Claude pick arbitrarily. Check them together.
- Root CLAUDE.md is re-read after `/compact`; nested files and path-scoped rules reload only on demand.
- Subdirectory files and path-scoped rules have a per-file size cap; content past it is not seen until Claude chooses to read it.
- If the repo has both AGENTS.md and CLAUDE.md, Claude reads only CLAUDE.md by default.

## Format

- Short sections under headers: Commands, Conventions, Gotchas are usually enough.
- One fact per bullet, imperative, concrete, checkable.
- No preamble, no "this file provides guidance to Claude", no project marketing.
- Say what to do, not why, unless the reason prevents a likely wrong generalisation.

## Process

When creating:

1. Start from `/init` output or a blank file, never a copied template.
2. Delete everything that fails the test. Most of the work is removal.
3. Verify every command by running it or finding it in the build config.

When reviewing or pruning:

1. If available, run `/doctor prompt-audit` and `/doctor` first and fold in their findings.
2. Read the root file plus every nested CLAUDE.md, CLAUDE.local.md, AGENTS.md and `.claude/rules/` file in scope.
3. Check every referenced path, command and tool still exists.
4. Classify each line as KEEP, CUT, MOVE (with destination) or REWRITE (with new text), citing the test or section above that decides it.
5. Present the classification and the proposed resulting file. Flag lines whose removal you are unsure about rather than cutting them silently.
6. Wait for approval before writing. Apply MOVE items as separate files or settings changes, and report which hooks or deny rules need to be created.
