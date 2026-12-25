# Coding rules for C#

The axioms of [Coding Playbook, Chapter 2](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/README.md), condensed into rules for C#, plus a few rules from [Chapter 3][C3] and [Chapter 4][C4]. Each rule assumes you know the concept; the link after it is the why. The same rules for Java: [Coding rules for Java](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/coding-rules-java.md).

These are **requirements, not suggestions**. Copy this file into a repository to adopt the axioms as its baseline. Keep it as is, and add project-specific rules in a separate file.

The first five sections can be checked by reading the code. The last one can't, so it has to be weighed and applied.

## Data

- **Data is immutable records.** No setters, immutable collections all the way down; a change is a new value (`order with { Status = … }`). ([Axiom 3][A3])
- **Business logic never mixes data and behavior.** Records hold data, functions hold behavior. Only two kinds of code mix them: code a framework shapes (controllers, event subscriptions, background workers, UI handlers, ORM entities, DTOs), and shell classes that hold a resource (a connection, a cache). ([Axiom 2][A2])
- **Name data with nouns, functions with verbs, private helpers included.** `Cart`, `CalculateTotal`, never `Total`. `Is`/`Has`/`Can` predicates, `ToX`/`FromX` conversions and an `Of` that always builds its own type (`Cart.Of(lines)`) count as verbs. Exceptions: names a language or framework gives you (`ToString()`), and DSLs (`From`, `Where`, `Given`). ([Axiom 2][A2])
- **A name never mentions logging, tracing or metrics:** `SaveOrder`, never `SaveOrderAndLog`. A function that only logs starts with `Log` and names the event (`LogConnectionLost`), `[LoggerMessage]` methods included. ([Chapter 3][C3])
- **A test's name is a fact, not an action:** the situation and its outcome (`PaidOrder_InsideRefundWindow_IsRefunded`). A function's test class is named after the function. ([Chapter 4][C4])
- **A primitive with rules is a value object, parsed where it enters.** A private constructor and a `Parse` that returns a `Result`. Code past the boundary takes the value object and never validates again. ([Axiom 19][A19])
- **A value object is a `sealed record` with a private constructor.** Declare it without a positional parameter list, whose constructor would be public. ([Axiom 19][A19])
- **Code that works with any member of a value-object family takes a `sealed record` of its own,** which each member converts to explicitly (`ToContainerName()`); never the shared base. Code that branches on the member takes a union. ([Axiom 19][A19], [Axiom 22][A22])
- **Cases with different data are a discriminated union.** An `abstract record` parent, one `sealed record` per case, each with only its own fields. Never a status enum plus nullable fields. Constants without data stay an `enum`. ([Axiom 22][A22], [Axiom 23][A23])
- **A type nests only when it is private and only its file uses it.** Once another file or a test needs it, it gets its own file. Exceptions: the cases of a union, and one test class per function. ([Chapter 3][C3t])

## Pure functions

- **A pure function is `static`, in a `static class` that acts as a module,** or a method on an immutable record. Never an instance method on a class with mutable fields or injected services. ([Axiom 6][A6])
- **It reads only its parameters.** No clock, randomness, static field, global, ambient context or service locator. ([Axiom 1][A1], [Axiom 4][A4])
- **It acts only through its return value.** No I/O, logging, changed parameters, or exceptions for expected outcomes. ([Axiom 4][A4], [Axiom 5][A5])
- **Every outcome is in the return type.** Absence is `T?` (with nullable reference types on), failure is `Result<T, E>`, and nothing to return but the result flows on is `Result<Unit, E>`. No `null` for absence, no sentinel values, no `out` parameters. ([Axiom 7][A7], [Axiom 14][A14], [Axiom 16][A16], [Axiom 17][A17])
- **No `bool` or enum parameter that switches the body.** Write two functions. ([Axiom 8][A8])
- **Behavior passed in is a function.** A `Func` or `Action` parameter, not a one-method interface or a strategy class. ([Axiom 10][A10], [Axiom 11][A11])
- **Collections are transformed, not looped over.** `Select`, `Where`, `Aggregate`; no mutable accumulators. ([Axiom 11][A11])

## Matching

- **A union is matched with `Match` or `Handle`.** Each union declares them once; every consumer calls them. A `switch` stays only over a C# 15 `union` (with a `null` arm where it can be `default`), a type that was never closed (`object`, `T?`, `enum`), or where a catch-all case is a real decision ("any other event: no change"). ([Axiom 12][A12m])
- **`Match` when every branch returns a value, `Handle` when every branch only acts.** A generator's overload that takes actions counts as `Handle`, such as Dunet's `void Match`. ([Axiom 12][A12h])
- **Gather, decide and act never share a line.** A pure call goes into a named value, `var decision = Decide(…);`, and the match or the impure call follows on the next line. Never `Decide(…).Handle(…)`, `Save(Decide(…))` or `Decide(Load(…))`. ([Axiom 12][A12c])

## Failures

- **Expected failures are returned, unexpected ones are thrown.** A failure that is a normal outcome is a `Result`; a bug or a broken invariant throws. Where you wrap an API that throws, catch its expected exceptions there, once, and return them as a `Result`. ([Axiom 17][A17l])
- **`Result`s are composed, not checked.** `Map`, `Bind` and `MapError`, never `if (result.IsSuccess)`. Steps that can fail form a railway: the first failure skips the rest. Effects are chained the same way only when nothing is decided between them, every failure ends the process, and stopping halfway does no harm. Otherwise it is a sandwich or a loop. ([Axiom 18][A18], [Axiom 20][A20])
- **A type pattern on one case of a `Result` or an `Option` is the same check.** `result is Success<T, E>` drops the failure without saying so. Use `Match`, also for a yes/no question. The pattern stays in the type's own functions (`Map`, `Combine`), in a test that asserts the case, and around a `yield return`, which a lambda can't hold. ([Axiom 18][A18])
- **Independent validation errors are accumulated** with `Combine`, not stopped at the first. ([Axiom 21][A21])

## Core and shell

- **A unit of work is one sandwich: gather, decide, act.** Impure reads, then pure calls, then impure writes, with no effect between the pure calls. The exception is a chain of effects with nothing to decide (see *Failures*). ([Axiom 13][A13])
- **The framework shapes the shell's entry points; these rules shape what runs inside them.** The shell is ordinary object-oriented code: classes, constructor injection, and state where state is needed. ([Axiom 13][A13])
- **The shell is all the code with effects; an entry point is only where the framework calls it.** Keep effects in the entry point until a part earns its own home: it holds state between calls, hides a system owned by others, names a query that is hard to read, is a library's API, or is a unit of work that several entry points repeat or that is the whole application behind its entry point (a use case). That home is a static method that takes values and dependencies, never the framework's own types, or a concrete class when it holds state or many dependencies; it has no interface for a single implementation, each call to it is one gather or act step except a use case, which runs a whole unit of work, and a use case never calls another. ([Axiom 13][A13])
- **A decision about what should happen returns an action union;** the shell carries it out. ([Axiom 24][A24])
- **A lifecycle with more than two states is a finite state machine:** a pure `Transition(state, command)` returning the event. A repeated command returns `NoChange`, not an error. ([Axiom 25][A25])
- **A long-running process is a loop around `Transition`:** read the state, carry out its effect, wait for the event, transition, repeat. Cancelling it ends the loop normally, with what it has done so far; a one-shot unit of work lets the cancellation exception propagate. ([Axiom 27][A27])
- **A session's working memory is a context object, passed explicitly.** Owned by the shell, never seen by the core, never static, ambient or `AsyncLocal`. ([Axiom 26][A26])

## Judgment calls

These can't be checked from the code alone. Whoever writes the code, a person or an agent, weighs them and applies them.

- **One name per domain concept,** taken from the domain and used unchanged in code, tests and conversation. ([Axiom 0][A0])
- **One reason to change per function.** ([Axiom 8][A8])
- **Share code that must change together, not code that looks alike.** If changing or fixing one copy and forgetting the other would be a mistake, share it at the second copy; wait for a third only while you can't tell. What passes this test is normally a pure rule: shell code stays where it is by default, and a technical helper or a whole unit of work is the exception. Copies that can't share code get a test that fails when one is forgotten, or at least a note at each. ([Axiom 8][A8])
- **Prefer what the compiler checks** over meanings, positions and call order that only a convention carries. ([Axiom 9][A9])
- **One round of gather, decide, act per unit of work.** A second round, for a read that depends on a decision, is a smell: try reading everything up front, or splitting the unit of work, before keeping it. ([Axiom 13][A13])
- **Eliminate an error before you return it.** If a narrower type can make it impossible, it isn't an outcome. ([Axiom 17][A17l])
- **An error is a `string` until a caller branches on it.** Then it gets a named case. ([Axiom 19][A19])
- **Use typestate only when a wrong call order does real harm.** ([Axiom 28][A28])
- **Hide only a decision likely to change,** behind a small surface in domain words. Never hide inputs, effects or failures. ([Axiom 1][A1])

[A0]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-00-ubiquitous-language.md
[A1]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-01-explicit-over-implicit.md
[A2]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-02-data-is-not-behavior.md
[A3]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-03-immutability.md
[A4]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-04-side-effects.md
[A5]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-05-impure-functions.md
[A6]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-06-pure-functions.md
[A7]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-07-honest-total-signatures.md
[A8]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-08-cohesion.md
[A9]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-09-connascence.md
[A10]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-10-first-class-functions.md
[A11]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-11-higher-order-functions.md
[A12c]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-12-pattern-matching.md#convention-match-on-a-named-value-never-on-an-inline-call
[A12m]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-12-pattern-matching.md#switch-or-match
[A12h]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-12-pattern-matching.md#when-the-branches-only-act-handle
[A13]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-13-impureim.md
[A14]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-14-maybe.md
[A16]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-16-unit.md
[A17]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-17-result.md
[A17l]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-17-result.md#the-ladder-eliminate-then-return-then-fail-fast
[A18]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-18-result-combinators.md
[A19]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-19-value-objects.md
[A20]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-20-railway.md
[A21]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-21-validation.md
[A22]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-22-discriminated-unions.md
[A23]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-23-illegal-states.md
[A24]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-24-pure-functions-returning-actions.md
[A25]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-25-state-machines.md
[A26]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-26-session-context.md
[A27]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-27-stateful-shell.md
[A28]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-28-typestate.md
[C3]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter3/01-naming.md#functions-every-one-gets-a-verb
[C3t]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter3/02-formatting.md#a-nested-type-is-private-to-its-file
[C4]: https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter4/02-readable-tests.md#a-test-name-states-a-fact

---

← [Chapter 2 Contents](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/README.md)
