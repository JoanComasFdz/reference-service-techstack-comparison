# Baseline Comparison Report

**Generated:** {generated}

## What This Compares

**A baseline, not a race.** Every service does the same work on its framework's defaults: it consumes events one at a time and stores each one, and one API client waits for each answer before sending the next call. The tables show what each stack delivers and what it costs before anyone tunes it, so its trade-offs can be weighed: speed (events and calls per second), CPU (time per event and per call), memory, and warmup (how long a JIT runtime needs to reach full speed, which matters for short bursts). No stack wins every measure. It doesn't measure how much load a stack can take, how far it can be tuned, or many clients and parallel processing. Each service's README says which libraries it uses and where it deviates from the common setup: two services on the same language can differ in more than their runtime, such as how they reach the database.

## Test Environment

**Hardware & System:**
- **CPU Model:** Intel(R) Core(TM) Ultra 7 255H
- **CPU Cores:** 16 cores
- **Total Memory:** 15.31 GB (WSL's share, not the Windows host's)
- **Platform:** Linux 6.6.87.2-microsoft-standard-WSL2
- **.NET Version:** {dotnet version}
- **Tester Commit:** not recorded

**Storage (1 drive(s) seen by WSL, not the Windows host's):**

**Drive 1:** sdd
- **Type:** SSD
- **Model:** Virtual Disk
- **Capacity:** 1.0T

**Test Run Information:**
- **Start Time:** 2026-12-17 09:05:07 UTC
- **End Time:** 2026-12-17 09:08:19 UTC
- **Total Duration:** 3m 12s
- **Number of Services Tested:** 3

## Test Runs Overview (sorted by Runtime - not ranked)

| # | Test Date (UTC) | Process | Runtime (s)* | Events | Events Stored** | API Duration | Workers |
|---|-----------------|---------|--------------|--------|-----------------|--------------|---------|
| 1 | 2026-12-17 09:05:07 | goReferenceService | 72.35 | 1000 | N/A | 30s | 1 |
| 2 | 2026-12-17 09:06:07 | rustReferenceService | 72.35 | 1000 | N/A | 30s | 1 |
| 3 | 2026-12-17 09:07:07 | java21ReferenceService (aborted) | 72.35 | 1000 | N/A | 30s | 1 |

*Runtime: not ranked. It includes the warmup, which a JIT runtime needs longer for; the warmup table ranks the time it lost before full speed.

**Events Stored: the rows in the service's database after the event test, which started empty: one per event when the service stored every event it answered. N/A for reports written before they were counted.

**⚠️ Aborted runs:** their API test stopped early, so their numbers are partial. They are shown, but get no medal and no highlight.

- java21ReferenceService: read API test aborted (Aborting: 5 consecutive failures detected)

**Medals and noise:** a value marked ± is a run's average, with the 95 % interval of that average from the run's own samples (neighbouring samples that move together count as fewer); the warmup's time lost carries its interval in seconds. A run shares a place's medal when its gap to that place's best run is within the noise of both (their intervals combined, √(a² + b²)). A value marked ±? has too few samples (or too few independent ones, as in a run still ramping up, or an event test of a few seconds) to estimate its noise: it shares the place of the run it is compared with, however large the gap looks, so a longer test is what tells them apart. P95 and P99 carry ± in milliseconds, the 95 % interval of the percentile from the run's own requests; memory carries ±3.0%, the spread seen between identical runs, since its samples give no interval. Peaks and minimums of a throughput are one 500 ms window each, so they are shown, not ranked; error % is counted, so exact. The interval covers the noise inside a run, not what changes from one run to the next.

## At a Glance (sorted by service - each value with its place in its own table)

| # | Process | Events/s | Read calls/s | Write calls/s | CPU ms/event | CPU ms/call | CPU ms/write | Peak Memory (MiB) | Warmup lost (s) |
|---|---------|----------|--------------|---------------|--------------|-------------|--------------|-------------------|-----------------|
| 1 | goReferenceService | 250.00 #1 | 995.92 #1 | 299.99 #1 | 4.494 #1 | 0.457 #1 | 2.000 #1 | 55.00 #1 | 0.40 #1 |
| 2 | java21ReferenceService (aborted) | 150.00 | 597.55 | 299.99 | 7.490 | 1.270 | 3.333 | 91.67 | 1.11! |
| 3 | rustReferenceService | 200.00 #1 | 796.74 #2 | 299.99 #1 | 5.617 #1 | 0.715 #1 | 2.500 #1 | 68.75 #2 | 0.62 #1 |

Each value is the one its own table ranks, with the place it took there: #1 is the best, and runs within each other's noise share a place, so the places run 1, 1, 2. A run that isn't ranked (marked in its name) shows its value without a place, and so does a warmup lost marked !, which its table doesn't rank. No stack wins every column: the table shows what each one gives up for what it gets.

## Throughput Comparison

### Event Processing Throughput (sorted by Avg - higher is better)

| # | Process | Avg (events/s) | Peak (events/s) | Min (events/s)* | Std Dev** | CV%*** | Ramp %† |
|---|---------|----------------|-----------------|-----------------|-----------|--------|---------|
| 1 | goReferenceService | 250.00 ±79.8% 🥇 | 260.50 | 240.13 | 125.38 | 66.8 | N/A |
| 2 | rustReferenceService | 200.00 ±79.8% 🥇 | 208.40 | 192.10 | 100.30 | 66.8 | N/A |
| 3 | java21ReferenceService (aborted) | 150.00 ±79.8% | 156.30 | 144.08 | 75.23 | 66.8 | N/A |

Avg (events/s) is ranked; Peak and Min are not: each is one 500 ms window, a single sample with no margin, so a medal on it would rank one lucky or unlucky half-second.

*Min (events/s): Lowest throughput recorded during testing (excludes zero values).

**Std Dev: Standard deviation of the throughput. Not ranked: it shows whether a service runs steadily or in bursts, and a slower service varies less.

***CV%: Coefficient of variation (std dev / mean × 100), the variation relative to the average. Not ranked, for the same reason.

†Ramp %: how much slower the first 10 % of the samples were than the second half. Above 5 %, the service was still warming up during the measured phase, and its averages include that.

### API Throughput (sorted by Avg - higher is better)

| # | Process | Successful Requests | Errors | Error % | Avg (calls/s) | Peak (calls/s) | Min (calls/s)* | Std Dev** | CV%*** | Avg Response Time (ms)**** | P95 (ms) | P99 (ms) | Ramp %† |
|---|---------|---------------------|--------|---------|---------------|----------------|----------------|-----------|--------|----------------------------|----------|----------|---------|
| 1 | goReferenceService | 29970 | 30 | 0.10 🥇 | 995.92 ±3.7% 🥇 | 1010.25 | 980.40 | 14.93 | 1.5 | 0.82 | 1.34 ±? 🥇 | 2.14 ±? 🥇 | N/A |
| 2 | rustReferenceService | 23976 | 24 | 0.10 🥇 | 796.74 ±3.7% 🥈 | 808.20 | 784.32 | 11.94 | 1.5 | 0.82 | 1.34 ±? 🥇 | 2.14 ±? 🥇 | N/A |
| 3 | java21ReferenceService (aborted) | 17982 | 18 | 0.10 | 597.55 ±3.7% | 606.15 | 588.24 | 8.96 | 1.5 | 0.82 | 1.34 ±? | 2.14 ±? | N/A |

Avg (calls/s) is ranked; Successful Requests, Peak and Min (calls/s) and Avg Response Time are not. With one worker, each call starts when the previous one has answered, so calls per second is one second divided by the average response time, and the successful requests are that rate times the test's duration: one result, written several ways, that wins one medal. P95 and P99 are ranked: they show the slowest calls, which the average hides.

*Min (calls/s): Lowest throughput recorded during testing (excludes zero values). Not ranked: P99 already shows the slow end.

**Std Dev: Standard deviation of the throughput. Not ranked: it shows whether a service runs steadily or in bursts, and a slower service varies less.

***CV%: Coefficient of variation (std dev / mean × 100), the variation relative to the average. Not ranked, for the same reason.

Successful Requests, Avg, Peak and Min (calls/s) and the response times count the successful requests only: a failed request, such as a 500 or a 404, is the cheapest answer a server can give. Reports written before this counted every request.

Errors and Error %: the failed requests (an unexpected status, or no answer), and their share of all requests, which is ranked: runs of different lengths make different counts. A run with more than 0.1 % failed requests gets no medal: the service was failing, not just slow.

****Response times as k6 measured them, per request, kept to 0.01 ms. N/A for reports written before they were recorded. P95 and P99 carry ± in ms: the 95 % interval of the percentile from the run's own requests (its order statistics), at least 0.01 ms; ±? when there were too few requests to bound it (or in a report from before it was recorded), and then it shares its place.

†Ramp %: how much slower the first 10 % of the samples were than the second half. Above 5 %, the service was still warming up during the measured phase, and its averages include that.

### Write API Throughput (sorted by Avg - higher is better)

| # | Process | Successful Requests | Errors | Error % | Avg (calls/s) | Peak (calls/s) | Min (calls/s)* | Std Dev** | CV%*** | Avg Response Time (ms)**** | P95 (ms) | P99 (ms) | Ramp %† |
|---|---------|---------------------|--------|---------|---------------|----------------|----------------|-----------|--------|----------------------------|----------|----------|---------|
| 1 | goReferenceService | 9000 | 0 | 0.00 🥇 | 299.99 ±? 🥇 | 305.12 | 295.50 | 6.80 | 2.3 | 3.25 | 6.50 ±? 🥇 | 9.75 ±? 🥇 | N/A |
| 2 | rustReferenceService | 9000 | 0 | 0.00 🥇 | 299.99 ±? 🥇 | 305.12 | 295.50 | 6.80 | 2.3 | 3.25 | 6.50 ±? 🥇 | 9.75 ±? 🥇 | N/A |
| 3 | java21ReferenceService (aborted) | 9000 | 0 | 0.00 | 299.99 ±? | 305.12 | 295.50 | 6.80 | 2.3 | 3.25 | 6.50 ±? | 9.75 ±? | N/A |

Avg (calls/s) is ranked; Successful Requests, Peak and Min (calls/s) and Avg Response Time are not. With one worker, each call starts when the previous one has answered, so calls per second is one second divided by the average response time, and the successful requests are that rate times the test's duration: one result, written several ways, that wins one medal. P95 and P99 are ranked: they show the slowest calls, which the average hides.

*Min (calls/s): Lowest throughput recorded during testing (excludes zero values). Not ranked: P99 already shows the slow end.

**Std Dev: Standard deviation of the throughput. Not ranked: it shows whether a service runs steadily or in bursts, and a slower service varies less.

***CV%: Coefficient of variation (std dev / mean × 100), the variation relative to the average. Not ranked, for the same reason.

Successful Requests, Avg, Peak and Min (calls/s) and the response times count the successful requests only: a failed request, such as a 500 or a 404, is the cheapest answer a server can give. Reports written before this counted every request.

Errors and Error %: the failed requests (an unexpected status, or no answer), and their share of all requests, which is ranked: runs of different lengths make different counts. A run with more than 0.1 % failed requests gets no medal: the service was failing, not just slow.

****Response times as k6 measured them, per request, kept to 0.01 ms. N/A for reports written before they were recorded. P95 and P99 carry ± in ms: the 95 % interval of the percentile from the run's own requests (its order statistics), at least 0.01 ms; ±? when there were too few requests to bound it (or in a report from before it was recorded), and then it shares its place.

†Ramp %: how much slower the first 10 % of the samples were than the second half. Above 5 %, the service was still warming up during the measured phase, and its averages include that.

### Warmup: Time Lost Before Full Speed (sorted by Lost - lower is better)

| # | Process | Lost (s)* | Events Lost (s) | Read Lost (s) | Write Lost (s) | Ran (s)** | Events*** | Read Calls*** | Write Calls*** |
|---|---------|-----------|-----------------|---------------|----------------|-----------|-----------|---------------|----------------|
| 1 | goReferenceService | 0.40 ±0.37 🥇 | 0.25 | 0.10 | 0.05 | 24.85 | 3500 | 6000 | 2000 |
| 2 | rustReferenceService | 0.62 ±0.37 🥇 | 0.39 | 0.16 | 0.08 | 24.85 | 3500 | 6000 | 2000 |
| 3 | java21ReferenceService (aborted) | 1.11 ±0.37! | 0.69 | 0.28 | 0.14 | 24.85 | 3500 | 6000! | 2000 |

*Lost (s): the seconds the warmup lost because the service wasn't yet at full speed, its events, read calls and write calls together: the time each part's batches took minus the time the same work takes at full speed (the median rate of its last 6 batches). A service at full speed from the first call loses about 0 s, however fast it is; a JIT runtime loses the time it pays before it runs at full speed, which a short burst of work pays too. ± is the 95 % margin from how much the last batches vary; runs within each other's margin share a medal. N/A for reports written before it was recorded, or when a part ran too few batches to tell.

**Ran (s): how long the warmup ran, not ranked: every service runs at least 12 batches of each part before its rate can be called steady, so this is mostly that fixed work divided by the service's speed.

***A count marked ! wasn't steady yet: that part reached its limit first, so full speed wasn't reached and its time lost is a lower bound.

A Lost marked ! is shown but not ranked: a part wasn't steady (its time lost is a lower bound, so the service could have lost more), or a part's time lost is below zero beyond its margin (its last batches were slower than its first, so what it calls full speed isn't). Either would win the medal for the wrong reason.

## Resource Usage Comparison

### Process CPU Usage (sorted by CPU ms/event - lower is better)

| # | Process | CPU ms/event* | CPU ms/call* | CPU ms/write* | Avg CPU %** | Peak CPU %** | Events CPU %*** | API CPU %*** | Write CPU %*** |
|---|---------|---------------|--------------|---------------|-------------|--------------|-----------------|--------------|----------------|
| 1 | goReferenceService | 4.494 ±? 🥇 | 0.457 ±? 🥇 | 2.000 ±? 🥇 | 72.62 | 112.35 | 112.35 | 45.50 | 60.00 |
| 2 | rustReferenceService | 5.617 ±? 🥇 | 0.715 ±? 🥇 | 2.500 ±? 🥇 | 90.77 | 140.44 | 140.44 | 56.88 | 75.00 |
| 3 | java21ReferenceService (aborted) | 7.490 ±? | 1.270 ±? | 3.333 ±? | 121.03 | 187.25 | 187.25 | 75.83 | 100.00 |

*CPU ms/event, CPU ms/call and CPU ms/write: the CPU time the service spent per event consumed, per successful read call (GET /kpi) and per successful write call (POST /instrument-status), read from the operating system at the start and the end of each test. They compare the cost of the work, whatever its rate, so they are the ones ranked. ± is the 95 % margin from how much the service's CPU moved during the test, plus the two steps of the operating system's CPU clock (10 ms on Linux) each test's CPU time can be off by, over its work: in a short test of a cheap service, that step alone can be most of it. N/A for CPU ms/write in a run without a write test, or a report from before it was recorded.

**Avg CPU % and Peak CPU %: not ranked. 100 % is one core. The API tests run for a fixed time, and a faster service answers more requests in it, so it spends more CPU per second: a lower CPU % can mean a slower service, not a cheaper one.

***Events CPU %, API CPU % and Write CPU %: that CPU time over the event test's, the read API test's and the write API test's duration, not ranked for the same reason. Avg CPU % covers all three, so a service that finishes the events sooner has more of the API tests in it.

### Process Memory Usage (sorted by Avg - lower is better)

| # | Process | Avg Memory (MiB) | Peak Memory (MiB) |
|---|---------|------------------|-------------------|
| 1 | goReferenceService | 49.29 ±3.0% 🥇 | 55.00 ±3.0% 🥇 |
| 2 | rustReferenceService | 61.61 ±3.0% 🥈 | 68.75 ±3.0% 🥈 |
| 3 | java21ReferenceService (aborted) | 82.15 ±3.0% | 91.67 ±3.0% |

Memory is the service's resident memory (RSS), sampled every 500 ms. It is a level, not a noisy average, so its samples give no interval; ±3.0% is the spread seen between identical runs of one service (up to 3.7 % in peak memory over five runs), so runs that close share a medal.

### System-Wide Metrics* (in run order - not ranked)

| # | Process | Avg System CPU % | Peak System CPU % | Avg System Memory (MiB) |
|---|---------|------------------|-------------------|-------------------------|
| 1 | goReferenceService | 36.06 | 42.13 | 8050.06 |
| 2 | rustReferenceService | 36.06 | 42.13 | 8050.06 |
| 3 | java21ReferenceService (aborted) | 36.06 | 42.13 | 8050.06 |

*The whole machine during each run, as context: the service is only part of it (the host's other processes, and under WSL2 the memory the VM holds), so these are not ranked.

## Performance Highlights

- **Fastest Event Processing:** goReferenceService - 250.00 events/s (tied with rustReferenceService: within noise)
- **Fastest API Throughput:** goReferenceService - 995.92 calls/s
- **Fastest Write API Throughput:** goReferenceService - 299.99 calls/s (tied with rustReferenceService: noise unknown)
- **Lowest CPU per Event:** goReferenceService - 4.494 ms (tied with rustReferenceService: noise unknown)
- **Lowest CPU per API Call:** goReferenceService - 0.457 ms (tied with rustReferenceService: noise unknown)
- **Lowest CPU per Write Call:** goReferenceService - 2.000 ms (tied with rustReferenceService: noise unknown)
- **Lowest Peak Memory Usage:** goReferenceService - 55.00 MiB
- **Least Time Lost to Warmup:** goReferenceService - 0.40 s (tied with rustReferenceService: within noise)

