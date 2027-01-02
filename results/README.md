# Benchmark results

Official benchmark results, one folder per hardware setup, each holding the folders of its runs.

## Running an official benchmark

Run [`run.sh`](../run.sh) from the repository root. It has no options:

```bash
./run.sh
```

It installs and verifies the tools ([`setup-environment.sh`](../scripts/infrastructure/setup/setup-environment.sh) `--non-interactive`, which can edit `~/.bashrc` / `~/.zshrc`), then runs [`run-all-tests.sh`](../scripts/tools/testing/run-all-tests.sh) with the official parameters:

- 20,000 events
- 120 s API test, 1 worker
- GraalVM services built as native executables (`--native`)
- every service, one after another

Results go to `test-results-<timestamp>/` in the repository root; the comparison report is `test-report-<timestamp>-summary.md` in that folder. The log is in `logs/run-all-setup-test.log`.

For a reproducible run: close other applications, leave the machine idle, and disconnect the network once the setup has finished. Run more than once and compare: some variation (background processes, thermal throttling, CPU frequency scaling) is normal.

## Adding your results

1. Create a folder named `{cpu}-{ram}-{storage}-{os}`, for example `intel-i9-13900k-64gb-nvme-ubuntu2404`, `amd-ryzen9-7950x-32gb-ssd-debian12` or `apple-m2-pro-16gb-ssd-macos14`. CPU: brand and model; RAM: total size; storage: `nvme`, `ssd`, `hdd` or `raid`; OS: distribution and major version (`windows11-wsl2` for WSL).
2. Copy the whole run folder, `test-results-<timestamp>/`, into it: the comparison, each run's JSON report and chart, and the run log (`logs/run-all-setup-test.log`, copied into the run folder). They are gitignored, so add them with `git add -f`.
3. Open a pull request.

## Reading results

The benchmark is a baseline, not a race: every stack does the same work, one event and one API call at a time, on its framework's defaults, so you can weigh speed, CPU, memory and warmup time against each other. No stack wins every measure. [What this comparison is for](../README.md#what-this-comparison-is-for) says what it does and doesn't measure.

Event processing and API throughput are reported in events and calls per second (higher is better); CPU as the CPU time per event and per call, and memory as RSS in MiB (lower is better). The top three places in a ranked column get a medal, shared when two runs are within each other's noise; [the comparison](../performance-tester-dotnet/src/PerformanceTester.Reporting/README.md#the-comparison) says which columns are ranked and why.

The coefficient of variation (CV%) shows how stable the throughput was: under 5% is very stable, 5–10% acceptable, 10–20% noticeably variable, above 20% inconsistent. It gets no medal: a slower service varies less, so it says whether a service works steadily or in bursts, not which is better.

A pair of services on the same runtime can differ in more than the runtime. The .NET Native AOT services (`dotnet<v>aot`) use raw SQL through Npgsql, while their JIT counterparts (`dotnet<v>`) use EF Core, because Microsoft marks [EF Core's Native AOT support as experimental and not recommended for production](https://learn.microsoft.com/en-us/ef/core/performance/nativeaot-and-precompiled-queries). The gap between those two is the runtime's and the data layer's together. Each service's README lists what it uses.

Compare results only between similar machines: CPU architecture and core count, memory, storage, operating system and virtualization (WSL2, VMs, containers) all change the numbers.
