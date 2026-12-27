# Coding rules for C#

The axioms of [Coding Playbook, Chapter 2](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/README.md), condensed into rules for C#, plus a few rules from [Chapter 3][C3], [Chapter 4][C4] and [Chapter 6][C6]. Each rule assumes you know the concept; the link after it is the why. The same rules for Java: [Coding rules for Java](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/coding-rules-java.md).

These are **requirements, not suggestions**. Copy this file into a repository to adopt the axioms as its baseline. Keep it as is, and add project-specific rules in a separate file.

The first five sections can be checked by reading the code. The last one can't, so it has to be weighed and applied.

## Data

- **Data is immutable records.** No setters, immutable collections all the way down; a change is a new value (`order with { Status = … }`). ([Axiom 4][A4])
- **Business logic never mixes data and behavior.** Records hold data, functions hold behavior. Only two kinds of code mix them: code a framework shapes (controllers, event subscriptions, background workers, UI handlers, ORM entities, DTOs), and shell classes that hold a resource (a connection, a cache). ([Axiom 3][A3])
- **Name data with nouns, functions with verbs, private helpers included.** `Cart`, `CalculateTotal`, never `Total`. `Is`/`Has`/`Can` predicates, `ToX`/`FromX` conversions and an `Of` that always builds its own type (`Cart.Of(lines)`) count as verbs. Exceptions: names a language or framework gives you (`ToString()`), and DSLs (`From`, `Where`, `Given`). ([Axiom 3][A3])
- **A name never mentions logging, tracing or metrics:** `SaveOrder`, never `SaveOrderAndLog`. A function that only logs starts with `Log` and names the event (`LogConnectionLost`), `[LoggerMessage]` methods included. ([Chapter 3][C3])
- **A test's name is a fact, not an action:** the situation and its outcome (`PaidOrder_InsideRefundWindow_IsRefunded`). A function's test class is named after the function. ([Chapter 4][C4])
- **A primitive with rules is a value object, parsed where it enters.** A private constructor and a `Parse` that returns a `Result`. Code past the boundary takes the value object and never validates again. ([Axiom 20][A20])
- **A value object checks only its own value.** One that points at something external (a path, a URL, a table) never checks that it is there, and neither does an `Exists` call before the use: the code that uses it finds out, and returns that as an expected failure. A fact read through an effect is parsed from what was read; `Parse` itself has no effects. ([Axiom 20][A20e])
- **A value object is a `sealed record` with a private constructor.** Declare it without a positional parameter list, whose constructor would be public. ([Axiom 20][A20])
- **Code that works with any member of a value-object family takes a `sealed record` of its own,** which each member converts to explicitly (`ToContainerName()`); never the shared base. Code that branches on the member takes a union. ([Axiom 20][A20], [Axiom 23][A23])
- **Cases with different data are a discriminated union.** An `abstract record` parent, one `sealed record` per case, each with only its own fields. Never a status enum plus nullable fields. Constants without data stay an `enum`. ([Axiom 23][A23], [Axiom 24][A24])
- **A type nests only when it is private and only its file uses it.** Once another file or a test needs it, it gets its own file. Exceptions: the cases of a union, and one test class per function. ([Chapter 3][C3t])

## Pure functions

- **A pure function is `static`, in a `static class` that acts as a module,** or a method on an immutable record. Never an instance method on a class with mutable fields or injected services. ([Axiom 7][A7])
- **It reads only its parameters.** No clock, randomness, static field, global, ambient context or service locator. ([Axiom 1][A1], [Axiom 5][A5])
- **It acts only through its return value.** No I/O, logging, changed parameters, or exceptions for expected outcomes. ([Axiom 5][A5], [Axiom 6][A6])
- **Every outcome is in the return type.** Absence is `T?` (with nullable reference types on), failure is `Result<T, E>`, and nothing to return but the result flows on is `Result<Unit, E>`. No `null` for absence, no sentinel values, no `out` parameters. ([Axiom 8][A8], [Axiom 15][A15], [Axiom 17][A17], [Axiom 18][A18])
- **No `bool` or enum parameter that switches the body.** Write two functions. ([Axiom 9][A9])
- **Behavior passed in is a function.** A `Func` or `Action` parameter, not a one-method interface or a strategy class. ([Axiom 11][A11], [Axiom 12][A12])
- **Collections are transformed, not looped over.** `Select`, `Where`, `Aggregate`; no mutable accumulators. ([Axiom 12][A12])

## Matching

- **A union is matched with `Match` or `Handle`.** Each union declares them once; every consumer calls them. A `switch` stays only over a C# 15 `union` (with a `null` arm where it can be `default`), a type that was never closed (`object`, `T?`, `enum`), or where a catch-all case is a real decision ("any other event: no change"). ([Axiom 13][A13m])
- **`Match` when every branch returns a value, `Handle` when every branch only acts.** A generator's overload that takes actions counts as `Handle`, such as Dunet's `void Match`. ([Axiom 13][A13h])
- **Gather, decide and act never share a line.** A pure call goes into a named value, `var decision = Decide(…);`, and the match or the impure call follows on the next line. Never `Decide(…).Handle(…)`, `Save(Decide(…))` or `Decide(Load(…))`. ([Axiom 13][A13c])

## Failures

- **Expected failures are returned, unexpected ones are thrown.** A failure that is a normal outcome is a `Result`; a bug or a broken invariant throws. Where you wrap an API that throws, catch its expected exceptions there, once, and return them as a `Result`. ([Axiom 18][A18l])
- **`Result`s are composed, not checked.** `Map`, `Bind` and `MapError`, never `if (result.IsSuccess)`. Steps that can fail form a railway: the first failure skips the rest. Effects are chained the same way only when nothing is decided between them, every failure ends the process, and stopping halfway does no harm. Otherwise it is a sandwich or a loop. ([Axiom 19][A19], [Axiom 21][A21])
- **A type pattern on one case of a `Result` or an `Option` is the same check.** `result is Success<T, E>` drops the failure without saying so. Use `Match`, also for a yes/no question. The pattern stays in the type's own functions (`Map`, `Combine`), in a test that asserts the case, and around a `yield return`, which a lambda can't hold. ([Axiom 19][A19])
- **Independent validation errors are accumulated** with `Combine`, not stopped at the first. ([Axiom 22][A22])

## Core and shell

- **A unit of work is one sandwich: gather, decide, act.** Impure reads, then pure calls, then impure writes, with no effect between the pure calls. The exception is a chain of effects with nothing to decide (see *Failures*). ([Axiom 14][A14])
- **The framework shapes the shell's entry points; these rules shape what runs inside them.** The shell is ordinary object-oriented code: classes, constructor injection, and state where state is needed. ([Axiom 14][A14])
- **The shell is all the code with effects; an entry point is only where the framework calls it.** Keep effects in the entry point until a part earns its own home: it holds state between calls, hides a system owned by others, names a query that is hard to read, is a library's API, or is a unit of work that several entry points repeat or that is the whole application behind its entry point (a use case). That home is a static method that takes values and dependencies, never the framework's own types, or a concrete class when it holds state or many dependencies; it has no interface for a single implementation, each call to it is one gather or act step except a use case, which runs a whole unit of work, and a use case never calls another. ([Axiom 14][A14])
- **A decision about what should happen returns an action union;** the shell carries it out. ([Axiom 25][A25])
- **A lifecycle with more than two states is a finite state machine:** a pure `Transition(state, command)` returning the event. A repeated command returns `NoChange`, not an error. ([Axiom 26][A26])
- **A long-running process is a loop around `Transition`:** read the state, carry out its effect, wait for the event, transition, repeat. Cancelling it ends the loop normally, with what it has done so far; a one-shot unit of work lets the cancellation exception propagate. ([Axiom 28][A28])
- **A session's working memory is a context object, passed explicitly.** Owned by the shell, never seen by the core, never static, ambient or `AsyncLocal`. ([Axiom 27][A27])
- **Every log event has its own function, next to the code that uses it:** a private method of the class that logs. When a class feels crowded with them, they may move to a sibling class with the same name and the suffix `Logs` (`Refund`, `RefundLogs`). Everything the event needs is a typed parameter (`LogUserLoggedIn(logger, userId, method)`). Only what every line of a unit of work carries, such as a correlation ID, goes in the logging context, set once where that work, or that part of it, starts. ([Chapter 6][C6])
- **A log function is called from one place, and no two share a text,** so a line's text leads to where it was written. A second caller means a different event, which gets its own function, or the same work written twice, which moves into a use case, or into one gather or act step when only a part is repeated. A helper with many callers, such as a retry, doesn't log: the caller passes in what to do. ([Chapter 6][C6o])
- **Each case of a decision is logged where the shell handles it, before it is carried out.** A failure you return, you don't log: it is logged where it is handled, and carries a message, not a stack trace. An exception is logged once, where it is caught for good, never logged and thrown again, and as a parameter of its own, never inside the text. Only a cancellation is logged and thrown again, by the code that knows what was cancelled. ([Chapter 6][C6e])
- **The level follows the result.** Nothing misbehaved, an expected no included: Information. Something misbehaved and the result is still a success: Warning. The work, or a part of it, is reported as failed: Error. ([Chapter 6][C6l])
- **A log line is an event with fields.** The text is constant, never an interpolated string; the values are fields, with the same name in every line, and a number's name says its unit (`DurationSeconds`). ([Chapter 6][C6s])
- **Logging is synchronous by default, to the console or a local file.** Never straight to a database or across the network. Async only on a hot path where writing the line was measured to be the problem, with an explicit choice to wait or drop when the queue is full. A log that can't be written or closed never breaks the work: say so once, on standard error. An audit trail is never async. ([Chapter 6][C6w])
- **Output for the user is not a log line.** What a command-line tool prints for the person running it has its own API (`screen.ShowSkippedFiles(3)`), never goes through the logger, and is tested. ([Chapter 6][C6u])
- **Log lines are never tested. An audit trail is not a log line:** it has its own API and storage (`RecordRefundApproved`, not `LogRefundApproved`), it is tested, and if the record can't be written, the work doesn't happen. ([Chapter 6][C6a])

## Judgment calls

These can't be checked from the code alone. Whoever writes the code, a person or an agent, weighs them and applies them.

- **One name per domain concept,** taken from the domain and used unchanged in code, tests and conversation. ([Axiom 0][A0])
- **One reason to change per function.** ([Axiom 9][A9])
- **Share code that must change together, not code that looks alike.** If changing or fixing one copy and forgetting the other would be a mistake, share it at the second copy; wait for a third only while you can't tell. What passes this test is normally a pure rule: shell code stays where it is by default, and a technical helper or a whole unit of work is the exception. Copies that can't share code get a test that fails when one is forgotten, or at least a note at each. ([Axiom 9][A9])
- **Ask what a caller can get wrong, and who tells them:** the compiler, the first run, a person, or production. Move each mistake as far up that list as it can go, for every function, not only the important ones. Everything a call needs is a typed parameter, never an earlier call the caller must remember (`AddContext(…)`). ([Axiom 2][A2])
- **Prefer what the compiler checks** over meanings, positions and call order that only a convention carries. ([Axiom 10][A10])
- **One round of gather, decide, act per unit of work.** A second round, for a read that depends on a decision, is a smell: try reading everything up front, or splitting the unit of work, before keeping it. ([Axiom 14][A14])
- **Eliminate an error before you return it.** If a narrower type can make it impossible, it isn't an outcome. ([Axiom 18][A18l])
- **An error is a `string` until a caller branches on it.** Then it gets a named case. ([Axiom 20][A20])
- **Use typestate when each state has its own set of operations.** When most operations are valid in most states, use a state machine. An injected service that has to connect first returns the connection (`EventPublisher.ConnectAsync`), and only the connection has the work. ([Axiom 29][A29])
- **Hide only a decision likely to change,** behind a small surface in domain words. Never hide inputs, effects or failures. ([Axiom 1][A1])

[A0]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-00-ubiquitous-language.md
[A1]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-01-explicit-over-implicit.md
[A2]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-02-hard-to-misuse.md
[A3]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-03-data-is-not-behavior.md
[A4]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-04-immutability.md
[A5]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-05-side-effects.md
[A6]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-06-impure-functions.md
[A7]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-07-pure-functions.md
[A8]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-08-honest-total-signatures.md
[A9]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-09-cohesion.md
[A10]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-10-connascence.md
[A11]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-11-first-class-functions.md
[A12]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-12-higher-order-functions.md
[A13c]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-13-pattern-matching.md#convention-match-on-a-named-value-never-on-an-inline-call
[A13m]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-13-pattern-matching.md#switch-or-match
[A13h]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-13-pattern-matching.md#when-the-branches-only-act-handle
[A14]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-14-impureim.md
[A15]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-15-maybe.md
[A17]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-17-unit.md
[A18]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-18-result.md
[A18l]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-18-result.md#the-ladder-eliminate-then-return-then-fail-fast
[A19]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-19-result-combinators.md
[A20]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-20-value-objects.md
[A20e]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-20-value-objects.md#values-that-point-at-something-external
[A21]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-21-railway.md
[A22]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-22-validation.md
[A23]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-23-discriminated-unions.md
[A24]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-24-illegal-states.md
[A25]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-25-pure-functions-returning-actions.md
[A26]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-26-state-machines.md
[A27]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-27-session-context.md
[A28]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-28-stateful-shell.md
[A29]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-29-typestate.md
[C3]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter3/01-naming.md#functions-every-one-gets-a-verb
[C3t]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter3/02-formatting.md#a-nested-type-is-private-to-its-file
[C4]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter4/02-readable-tests.md#a-test-name-states-a-fact
[C6]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter6/README.md#one-function-per-event
[C6e]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter6/README.md#which-events-get-a-line
[C6l]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter6/README.md#levels
[C6s]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter6/README.md#a-line-is-an-event-with-fields
[C6w]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter6/README.md#sync-by-default-async-on-a-hot-path
[C6o]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter6/README.md#one-function-one-caller
[C6a]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter6/README.md#an-audit-trail-is-not-a-log-line
[C6u]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter6/README.md#output-for-the-user-is-not-a-log-line

---

← [Chapter 2 Contents](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/README.md)
