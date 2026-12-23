# How much warmup a JIT service needs, and how to make it deterministic

Warmup time is a baseline measure in its own right: a JIT stack doesn't run at full speed until it has warmed up, which matters when the work comes in short bursts. The comparison ranks it in its warmup table.

Data: the committed run [`results/intel-core-ultra9-285hx-64gb-nvme-windows11-wsl2/test-results-20261218_224103/`](../results/intel-core-ultra9-285hx-64gb-nvme-windows11-wsl2/test-results-20261218_224103/) (20,000 events, 2 min API, 1 VU). Warmup in that run: 200 events, 10 read calls, 10 write calls (the tester then capped it at 10,000 events and 1,000 calls).

## 1. What the run shows

Event rate (events/s) by how many measured events had been consumed:

| Service | 0-1k | 1-2k | 2-3k | 3-5k | 5-7.5k | 7.5-10k | 10-15k | 15-20k |
|---|---|---|---|---|---|---|---|---|
| java25springboot | 157 | 244 | 312 | 314 | 340 | 385 | 408 | 412 |
| java21springboot | 301 | 364 | 367 | 377 | 412 | 383 | 427 | 445 |
| dotnet8 | 337 | 371 | 434 | 409 | 365 | 389 | 413 | 428 |
| dotnet10 | 411 | 456 | 452 | 477 | 459 | 476 | 460 | 471 |
| dotnet11 | 425 | 460 | 478 | 459 | 476 | 458 | 478 | 481 |
| rust (native, for noise) | 392 | 474 | 485 | 455 | 423 | 469 | 457 | 461 |
| dotnet10aot (native) | 538 | 539 | 546 | 547 | 516 | 514 | 517 | 523 |

Read API rate (calls/s) by seconds into the phase:

| Service | 0-2 | 2-5 | 5-10 | 10-15 | 15-20 | 20-30 | 30-45 | 45-60 | 60-120 |
|---|---|---|---|---|---|---|---|---|---|
| java25springboot | 438 | 693 | 831 | 830 | 1135 | 1077 | 1077 | 1239 | ~1240 |
| java21springboot | 647 | 897 | 846 | 1054 | 1085 | 1228 | 1272 | 1279 | ~1260 |
| .NET JIT, natives, Go, Rust, Bun, Python | flat within noise (±5-10 %) from the first seconds |

- **Spring Boot on the JVM** is the only stack that is far from warm: events keep improving until roughly 10,000-15,000 events (Java 21 is still creeping up at 20,000), the API until 30-45 s, about 35,000-50,000 calls. That ramp costs Java 25 18.5 % of its event average and 10.5 % of its API average.
- **.NET JIT** (8, 10, 11) loses 10-20 % in the first 1,000-2,000 events and is steady by about 3,000. Its API is already warm, because the event phase warmed the shared code.
- **Native and AOT** services (GraalVM, .NET AOT, Go, Rust) and Bun/Python show no ramp; their bucket-to-bucket noise is ±5-10 %, which sets the tolerance any warmup check can use.

## 2. Why those numbers, and why they are fairly predictable

Each event or request runs most of its methods about once, so "calls per method" is roughly "events or requests".

- **HotSpot (Java)**: C2, the optimising compiler, is triggered at about 5,000 invocations (`Tier4InvocationThreshold`) or 15,000 invocations plus loop iterations (`Tier4CompileThreshold`), after C1 has profiled the method. Spring's deep call stacks (MVC, Jackson, Hibernate/JDBC, AMQP listener) need many methods past that line, and compilation runs in the background, so the curve flattens around 10,000-15,000 events: what we see.
- **.NET**: a method is promoted after 30 calls, once no new Tier-0 code has been jitted for 100 ms; since .NET 8 Dynamic PGO adds an instrumented stage before the final tier. That is why .NET settles within 1,000-3,000 events.
- Thresholds are counts, so a count-based warmup is the deterministic part. The background compile queue and the 100 ms quiet timer are time-based, so the exact point still moves a little from run to run and machine to machine.

## 3. Options

**A. Fixed, larger warmup, same for every service (simplest).** 15,000 events, 40,000 read calls, 40,000 write calls. Covers Spring Boot JVM with a margin based on the HotSpot thresholds. Cost: about 1.5 min more per service, about 30 min more for the 19 services. Needs the caps raised (10,000 / 1,000 today). Deterministic in input, but it doesn't prove the service is warm.

**B. Warm until stable, with fixed rules (chosen, see section 5).** The same rule for every service: warm up in timed batches and stop once the rate has stopped improving, with a limit. The report records how much warmup each service needed, which is itself a fair comparison point (time to steady state is a real cost of a JIT stack). A fixed override keeps a run repeatable.

**C. Measure a steady-state window instead of warming longer.** Keep the warmup, and also report the event and API averages over the second half of each phase. Cheap and needs no extra time, but the headline numbers change meaning and "steady" is still decided after the fact.

**D. Make the JIT itself deterministic (not recommended as the default).** `-Xcomp` or lower `Tier4*` thresholds, .NET `TieredCompilation=false` or ReadyToRun, or the JDK 25 AOT cache with training profiles (JEP 515). These change the runtime's default configuration, which breaks the "every stack on defaults" rule unless recorded as a deviation. The JDK 25 AOT cache would fit better as an extra variant (like the `aot` and `graal` ones) than as a change to `java25springboot`.

## 4. Recommendation

Do B, and add a check from C as a guard: after each measured phase compare the first 10 % with the second half, and show it in the comparison. B makes the stopping rule deterministic and the same for all 19 services; the guard shows afterwards whether the measured window was warm.

## 5. What the tester does

- Events in batches of 500, then `GET /kpi` and `POST /instrument-status` in batches of 1,000 calls each, one at a time, every batch timed.
- After each batch: compare the median rate of the last 6 batches with the median of the 6 before. Stop when the last window is less than 3 % faster. With fewer than 12 batches there is nothing to compare, so the effective minimum is 6,000 events and 12,000 calls to each API.
- Limits: `--warmup-events` (default 30,000) and `--warmup-api-calls` (default 60,000, for each API). A part that reaches its limit first is recorded as not steady. `--warmup-fixed` always runs to the limits, to repeat a run exactly.
- The report records the warmup in `results.phase0_warmup`: for events, read calls and write calls, how many ran, how long they took, whether the rate was steady, each batch's time, and the time the part lost before full speed. The comparison adds a Ramp % column (first 10 % against the second half) to each throughput table.
- What the comparison ranks is the time lost, not how long the warmup ran (the "Warmup: Time Lost Before Full Speed" table, the "Least Time Lost to Warmup" highlight and the At a Glance column). Every service runs at least 12 batches of each part before the rule can call it steady, so the time the warmup ran is mostly that fixed work divided by the service's speed: on 21 Dec, five identical runs of Go and of Rust took 23 to 38 s and won all three medals on noise. The time lost is each part's batch times minus the time the same work takes at full speed (the median rate of its last 6 batches), with a 95 % margin from how much those 6 batches vary; runs within each other's margin share a medal. A service at full speed from the first call loses about 0 s, however fast it is; a JIT runtime loses what a short burst of work would pay too. A part that reached its limit before it was steady (marked `!`) has a lower bound.

  For one part with batches i = 1..n, each of n_i units taking t_i seconds, full speed R the median of n_i / t_i over the last 6 batches, and s the standard deviation of t_i − n_i / R over those 6 batches:

  $$\text{lost} = \sum_{i=1}^{n} t_i - \frac{\sum_{i=1}^{n} n_i}{R} \qquad \text{margin} = t_{0.975,\,5} \cdot s \cdot \sqrt{n}$$

  The ranked figure adds the three parts' time lost (events, read calls, write calls) and combines their margins as √(m₁² + m₂² + m₃²). t₀.₉₇₅,₅ ≈ 2.571 is Student's t for 6 batches. It is ranked only when all three parts were steady and none lost less than zero beyond its margin: a part stopped at its limit gives a lower bound, and a part whose last batches were slower than its first gives a negative figure; both are shown marked `!`, not ranked. Code: `performance-tester-dotnet/src/PerformanceTester.Orchestration/Warmup/WarmupCost.cs`.

Why long windows: a rule that compares 3 batches with the 3 before stopped Spring Boot JVM at about 4,500 events, during a plateau of its stepwise curve (Java 25 sits at ~314 events/s from 2,000 to 5,000 events, then climbs to ~410). Replayed on the 2026-12-18 samples, the chosen rule stops:

| | Events | API calls |
|---|---|---|
| Native, AOT, Go, Rust, Bun, Python, .NET JIT | 6,000-7,000 | 12,000-13,000 (Quarkus native 21: 15,000) |
| java21springboot | 10,000 | 26,000 |
| java25springboot | 14,000 | 22,000 |

Expected cost: about 40 s more per service that doesn't ramp, about 1.5-2 min per Spring Boot JVM service; roughly 15 min more for the 19 services.

Sources: HotSpot thresholds as printed by `-XX:+PrintFlagsFinal` (https://www.lmax.com/blog/?p=25750); .NET tiered compilation design (https://github.com/dotnet/runtime/blob/main/docs/design/features/tiered-compilation.md) and runtime config (https://learn.microsoft.com/dotnet/core/runtime-config/compilation); JEP 515 (https://openjdk.org/jeps/515). The exact Tier-3 defaults can be checked on each JDK with `java -XX:+PrintFlagsFinal -version | grep Tier`.
