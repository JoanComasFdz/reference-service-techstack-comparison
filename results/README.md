# Benchmark results

Official benchmark results, one folder per hardware setup, each holding the comparison report of one run.

## Running an official benchmark

Run [`run.sh`](../run.sh) from the repository root. It has no options:

```bash
./run.sh
```

It installs and verifies the tools ([`setup-environment.sh`](../scripts/infrastructure/setup/setup-environment.sh) `--non-interactive`, which can edit `~/.bashrc` / `~/.zshrc`), then runs [`run-all-tests.sh`](../scripts/tools/testing/run-all-tests.sh) with the official parameters:

- 20,000 events
- 120 s API load test, 1 worker
- GraalVM services built as native executables (`--native`)
- every service, one after another

Results go to `test-results-<timestamp>/` in the repository root; the comparison report is `test-report-<timestamp>-summary.md` in that folder. The log is in `logs/run-all-setup-test.log`.

For a reproducible run: close other applications, leave the machine idle, and disconnect the network once the setup has finished. Run more than once and compare: some variation (background processes, thermal throttling, CPU frequency scaling) is normal.

## Adding your results

1. Create a folder named `{cpu}-{ram}-{storage}-{os}`, for example `intel-i9-13900k-64gb-nvme-ubuntu2404`, `amd-ryzen9-7950x-32gb-ssd-debian12` or `apple-m2-pro-16gb-ssd-macos14`. CPU: brand and model; RAM: total size; storage: `nvme`, `ssd`, `hdd` or `raid`; OS: distribution and major version (`windows11-wsl2` for WSL).
2. Copy the run's `test-report-<timestamp>-summary.md` into it, keeping the file name.
3. Open a pull request.

## Reading results

Event processing and API throughput are reported in messages and calls per second (higher is better); CPU in percent and memory as RSS in MB (lower is better). The top three in each category get a medal.

The benchmark compares latency, not capacity: the API tests run one worker, so a higher calls per second means a shorter round trip per call, not a service that can take more load. No service runs near its limit.

The coefficient of variation (CV%) shows how stable the throughput was: under 5% is very stable, 5–10% acceptable, 10–20% noticeably variable, above 20% inconsistent. It gets no medal: a slower service varies less, so it says whether a service works steadily or in bursts, not which is better.

Compare results only between similar machines: CPU architecture and core count, memory, storage, operating system and virtualization (WSL2, VMs, containers) all change the numbers.
