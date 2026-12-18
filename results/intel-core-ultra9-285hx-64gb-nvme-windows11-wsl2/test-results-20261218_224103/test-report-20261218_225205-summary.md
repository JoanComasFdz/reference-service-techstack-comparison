# Test Results Comparison Report

**Generated:** 2026-12-18 22:55:13

## Test Environment

**Hardware & System:**
- **CPU Model:** Intel(R) Core(TM) Ultra 9 285HX
- **CPU Cores:** 24 cores
- **Total Memory:** 64.00 GB DDR5 @ 5600 MHz
- **Memory Manufacturer:** Hynix/Hyundai
- **Platform:** Linux Ubuntu 26.04.1 LTS
- **.NET Version:** 11.0.1

**Storage (2 physical drive(s) on Windows host):**

**Drive 1:** SAMSUNG MZVLC1T0HFLU-00BH1
- **Type:** SSD (NVMe)
- **Model:** SAMSUNG MZVLC1T0HFLU-00BH1
- **Capacity:** 953.9G

**Drive 2:** SAMSUNG MZVLC1T0HFLU-00BH1
- **Type:** SSD (NVMe)
- **Model:** SAMSUNG MZVLC1T0HFLU-00BH1
- **Capacity:** 953.9G

**Test Run Information:**
- **Start Time:** 2026-12-18 21:41:36
- **End Time:** 2026-12-18 22:52:05
- **Total Duration:** 1h 10m 29s
- **Number of Services Tested:** 19

## Test Runs Overview (sorted by Runtime - lower is better)

| # | Test Date | Process | Runtime (s) | Events | API Duration | Workers |
|---|-----------|---------|-------------|--------|--------------|---------|
| 1 | 2026-12-18 22:13:07 | dotnet11AotReferenceService | 168.76 🥇 | 20000 | 2m | 1 |
| 2 | 2026-12-18 22:06:25 | dotnet10AotReferenceService | 169.07 🥈 | 20000 | 2m | 1 |
| 3 | 2026-12-18 21:59:32 | dotnet9AotReferenceService | 170.56 🥉 | 20000 | 2m | 1 |
| 4 | 2026-12-18 22:09:30 | dotnet11ReferenceService | 173.94 | 20000 | 2m | 1 |
| 5 | 2026-12-18 21:52:34 | dotnet8AotReferenceService | 174.06 | 20000 | 2m | 1 |
| 6 | 2026-12-18 22:52:05 | rustReferenceService | 175.16 | 20000 | 2m | 1 |
| 7 | 2026-12-18 22:16:21 | goReferenceService | 175.20 | 20000 | 2m | 1 |
| 8 | 2026-12-18 22:02:42 | dotnet10ReferenceService | 175.58 | 20000 | 2m | 1 |
| 9 | 2026-12-18 21:55:46 | dotnet9ReferenceService | 176.74 | 20000 | 2m | 1 |
| 10 | 2026-12-18 22:24:50 | java21SpringBootReferenceService | 182.18 | 20000 | 2m | 1 |
| 11 | 2026-12-18 21:48:37 | dotnet8ReferenceService | 182.47 | 20000 | 2m | 1 |
| 12 | 2026-12-18 22:43:54 | java25SpringBootGraalReferenceService | 182.74 | 20000 | 2m | 1 |
| 13 | 2026-12-18 21:45:13 | dotnet7ReferenceService | 184.63 | 20000 | 2m | 1 |
| 14 | 2026-12-18 22:30:22 | java21SpringBootGraalReferenceService | 185.50 | 20000 | 2m | 1 |
| 15 | 2026-12-18 22:21:17 | java21QuarkusReferenceService-runner | 185.75 | 20000 | 2m | 1 |
| 16 | 2026-12-18 22:35:09 | java25QuarkusReferenceService-runner | 186.19 | 20000 | 2m | 1 |
| 17 | 2026-12-18 22:38:40 | java25SpringBootReferenceService | 191.06 | 20000 | 2m | 1 |
| 18 | 2026-12-18 21:41:36 | bunReferenceService | 197.68 | 20000 | 2m | 1 |
| 19 | 2026-12-18 22:47:13 | pythonReferenceService | 230.11 | 20000 | 2m | 1 |

## Throughput Comparison

### Event Processing Throughput (sorted by Avg - higher is better)

| # | Process | Avg (events/s) | Peak (events/s) | Min (events/s)* | Std Dev** | CV%*** |
|---|---------|----------------|-----------------|-----------------|-----------|--------|
| 1 | dotnet11AotReferenceService | 522.82 🥇 | 582.53 🥇 | 0.14 🥇 | 74.25 | 14.2 🥉 |
| 2 | dotnet10AotReferenceService | 516.75 🥈 | 566.52 🥉 | 0.14 🥇 | 72.33 | 14.0 🥈 |
| 3 | dotnet9AotReferenceService | 508.14 🥉 | 579.07 🥈 | 0.13 🥈 | 74.71 | 14.7 |
| 4 | dotnet8AotReferenceService | 474.14 | 542.51 | 0.12 🥉 | 72.49 | 15.3 |
| 5 | dotnet11ReferenceService | 463.65 | 522.49 | 0.14 🥇 | 68.83 | 14.8 |
| 6 | goReferenceService | 456.60 | 516.67 | 0.12 🥉 | 69.84 | 15.3 |
| 7 | dotnet10ReferenceService | 455.61 | 519.55 | 0.12 🥉 | 69.70 | 15.3 |
| 8 | rustReferenceService | 448.12 | 519.09 | 0.14 🥇 | 70.31 | 15.7 |
| 9 | dotnet9ReferenceService | 443.45 | 504.63 | 0.12 🥉 | 65.28 | 14.7 |
| 10 | java21SpringBootReferenceService | 398.27 | 501.24 | 0.13 🥈 | 74.68 | 18.8 |
| 11 | dotnet8ReferenceService | 396.62 | 479.07 | 0.12 🥉 | 67.27 | 17.0 |
| 12 | java25SpringBootGraalReferenceService | 383.86 | 454.26 | 0.14 🥇 | 60.01 | 15.6 |
| 13 | dotnet7ReferenceService | 375.21 | 444.62 | 0.13 🥈 | 53.79 🥉 | 14.3 |
| 14 | java21QuarkusReferenceService-runner | 369.02 | 435.76 | 0.12 🥉 | 63.17 | 17.1 |
| 15 | java21SpringBootGraalReferenceService | 368.83 | 444.16 | 0.13 🥈 | 58.75 | 15.9 |
| 16 | java25QuarkusReferenceService-runner | 364.10 | 441.09 | 0.12 🥉 | 60.26 | 16.6 |
| 17 | java25SpringBootReferenceService | 340.20 | 474.84 | 0.12 🥉 | 100.09 | 29.4 |
| 18 | bunReferenceService | 306.30 | 374.53 | 0.12 🥉 | 47.66 🥈 | 15.6 |
| 19 | pythonReferenceService | 201.75 | 245.44 | 0.14 🥇 | 27.17 🥇 | 13.5 🥇 |

*Min (events/s): Lowest throughput recorded during testing (excludes zero values). Higher values indicate better worst-case performance.

**Std Dev: Standard deviation measures throughput variability. Lower values indicate more consistent performance.

***CV%: Coefficient of variation (std dev / mean × 100). Lower values indicate more stable relative performance.

### API Throughput (sorted by Avg - higher is better)

| # | Process | Total Requests | Avg (calls/s) | Peak (calls/s) | Min (calls/s)* | Std Dev** | CV%*** | Avg Response Time (ms) |
|---|---------|----------------|---------------|----------------|----------------|-----------|--------|------------------------|
| 1 | goReferenceService | 233424 🥇 | 1944.94 🥇 | 2382.53 🥇 | 1098.88 🥇 | 257.81 | 13.3 | 0.514 🥇 |
| 2 | dotnet10AotReferenceService | 193043 🥈 | 1608.45 🥈 | 1907.91 | 880.66 | 204.14 | 12.7 🥉 | 0.622 🥈 |
| 3 | dotnet11AotReferenceService | 191560 🥉 | 1596.10 🥉 | 2043.96 🥈 | 943.06 🥈 | 225.37 | 14.1 | 0.627 🥉 |
| 4 | dotnet8AotReferenceService | 188473 | 1570.36 | 1955.83 🥉 | 891.19 🥉 | 220.60 | 14.0 | 0.637 |
| 5 | dotnet9AotReferenceService | 187931 | 1565.87 | 1928.20 | 838.80 | 230.29 | 14.7 | 0.639 |
| 6 | rustReferenceService | 184053 | 1533.59 | 1846.21 | 803.24 | 206.35 | 13.5 | 0.652 |
| 7 | java21QuarkusReferenceService-runner | 179524 | 1495.81 | 1934.11 | 831.08 | 209.56 | 14.0 | 0.669 |
| 8 | java25QuarkusReferenceService-runner | 172686 | 1438.83 | 1940.20 | 368.03 | 288.63 | 20.1 | 0.695 |
| 9 | dotnet11ReferenceService | 154137 | 1284.31 | 1566.99 | 661.49 | 181.90 | 14.2 | 0.779 |
| 10 | dotnet10ReferenceService | 147610 | 1229.96 | 1476.96 | 706.35 | 158.25 | 12.9 | 0.813 |
| 11 | bunReferenceService | 147153 | 1226.15 | 1511.12 | 707.53 | 165.81 | 13.5 | 0.816 |
| 12 | java21SpringBootGraalReferenceService | 145720 | 1214.15 | 1618.69 | 664.22 | 168.80 | 13.9 | 0.824 |
| 13 | java25SpringBootGraalReferenceService | 145624 | 1213.33 | 1467.09 | 646.95 | 149.04 | 12.3 🥈 | 0.824 |
| 14 | java21SpringBootReferenceService | 143301 | 1194.11 | 1586.03 | 361.17 | 245.87 | 20.6 | 0.837 |
| 15 | dotnet9ReferenceService | 139068 | 1158.74 | 1464.41 | 681.07 | 162.31 | 14.0 | 0.863 |
| 16 | java25SpringBootReferenceService | 136456 | 1137.08 | 1462.30 | 252.48 | 241.98 | 21.3 | 0.879 |
| 17 | dotnet8ReferenceService | 121981 | 1016.40 | 1312.56 | 684.48 | 140.97 🥈 | 13.9 | 0.984 |
| 18 | dotnet7ReferenceService | 112902 | 940.70 | 1266.54 | 566.49 | 145.04 🥉 | 15.4 | 1.063 |
| 19 | pythonReferenceService | 55878 | 465.57 | 542.01 | 288.91 | 55.59 🥇 | 11.9 🥇 | 2.148 |

*Min (calls/s): Lowest throughput recorded during testing (excludes zero values). Higher values indicate better worst-case performance.

**Std Dev: Standard deviation measures throughput variability. Lower values indicate more consistent performance.

***CV%: Coefficient of variation (std dev / mean × 100). Lower values indicate more stable relative performance.

## Resource Usage Comparison

### Process CPU Usage (sorted by Avg CPU % - lower is better)

| # | Process | Avg CPU % | Peak CPU % |
|---|---------|-----------|------------|
| 1 | rustReferenceService | 23.05 🥇 | 30.08 🥇 |
| 2 | goReferenceService | 32.23 🥈 | 44.15 🥈 |
| 3 | java25QuarkusReferenceService-runner | 34.04 🥉 | 81.64 |
| 4 | java21QuarkusReferenceService-runner | 36.07 | 82.04 |
| 5 | bunReferenceService | 38.00 | 56.23 🥉 |
| 6 | java21SpringBootGraalReferenceService | 40.46 | 62.41 |
| 7 | java25SpringBootGraalReferenceService | 43.01 | 64.20 |
| 8 | dotnet9AotReferenceService | 43.54 | 60.23 |
| 9 | dotnet8AotReferenceService | 43.95 | 62.17 |
| 10 | java21SpringBootReferenceService | 44.66 | 204.15 |
| 11 | dotnet10AotReferenceService | 44.79 | 64.22 |
| 12 | java25SpringBootReferenceService | 46.06 | 202.07 |
| 13 | pythonReferenceService | 49.01 | 67.79 |
| 14 | dotnet11AotReferenceService | 53.80 | 79.88 |
| 15 | dotnet8ReferenceService | 63.54 | 163.60 |
| 16 | dotnet7ReferenceService | 64.67 | 119.39 |
| 17 | dotnet9ReferenceService | 64.71 | 119.30 |
| 18 | dotnet10ReferenceService | 67.38 | 144.29 |
| 19 | dotnet11ReferenceService | 69.90 | 166.00 |

### Process Memory Usage (sorted by Avg - lower is better)

| # | Process | Avg Memory (MB) | Peak Memory (MB) |
|---|---------|-----------------|------------------|
| 1 | goReferenceService | 21.33 🥇 | 22.33 🥇 |
| 2 | rustReferenceService | 23.02 🥈 | 23.10 🥈 |
| 3 | dotnet9AotReferenceService | 43.89 🥉 | 56.24 |
| 4 | dotnet10AotReferenceService | 45.09 | 57.37 |
| 5 | dotnet8AotReferenceService | 45.64 | 48.63 🥉 |
| 6 | dotnet11AotReferenceService | 46.15 | 51.18 |
| 7 | pythonReferenceService | 82.72 | 82.76 |
| 8 | bunReferenceService | 92.46 | 98.00 |
| 9 | java25QuarkusReferenceService-runner | 100.32 | 149.55 |
| 10 | java21QuarkusReferenceService-runner | 112.02 | 165.09 |
| 11 | dotnet9ReferenceService | 145.01 | 159.68 |
| 12 | dotnet10ReferenceService | 152.59 | 166.37 |
| 13 | java25SpringBootGraalReferenceService | 154.50 | 198.28 |
| 14 | dotnet11ReferenceService | 155.55 | 165.17 |
| 15 | java21SpringBootGraalReferenceService | 172.90 | 214.53 |
| 16 | java21SpringBootReferenceService | 385.71 | 530.38 |
| 17 | java25SpringBootReferenceService | 400.56 | 635.69 |
| 18 | dotnet8ReferenceService | 639.90 | 704.93 |
| 19 | dotnet7ReferenceService | 3364.22 | 5838.98 |

### System-Wide Metrics (sorted by Avg System CPU % - lower is better)

| # | Process | Avg System CPU % | Peak System CPU % | Avg System Memory (MB) |
|---|---------|------------------|-------------------|------------------------|
| 1 | pythonReferenceService | 18.05 🥇 | 56.00 | 56526.46 🥇 |
| 2 | java21QuarkusReferenceService-runner | 21.97 🥈 | 55.00 | 57393.21 |
| 3 | java25SpringBootGraalReferenceService | 22.69 🥉 | 55.00 | 58046.63 |
| 4 | bunReferenceService | 23.22 | 59.00 | 56830.29 |
| 5 | java25QuarkusReferenceService-runner | 23.53 | 70.00 | 58422.83 |
| 6 | java21SpringBootReferenceService | 23.62 | 51.00 🥈 | 56669.94 |
| 7 | dotnet11ReferenceService | 24.71 | 60.00 | 57582.91 |
| 8 | dotnet9ReferenceService | 24.91 | 59.00 | 56537.73 🥈 |
| 9 | goReferenceService | 25.13 | 61.00 | 59470.76 |
| 10 | java21SpringBootGraalReferenceService | 25.19 | 57.00 | 57241.39 |
| 11 | rustReferenceService | 25.61 | 58.00 | 56613.91 🥉 |
| 12 | dotnet7ReferenceService | 25.87 | 65.00 | 59717.37 |
| 13 | dotnet10AotReferenceService | 26.06 | 49.00 🥇 | 57372.11 |
| 14 | dotnet9AotReferenceService | 26.12 | 59.00 | 56942.82 |
| 15 | dotnet10ReferenceService | 26.59 | 57.00 | 57019.36 |
| 16 | dotnet8AotReferenceService | 27.51 | 53.00 🥉 | 57307.31 |
| 17 | java25SpringBootReferenceService | 28.29 | 93.00 | 58977.88 |
| 18 | dotnet11AotReferenceService | 28.88 | 59.00 | 58388.72 |
| 19 | dotnet8ReferenceService | 31.83 | 57.00 | 56976.18 |

## Performance Highlights

- **Fastest Event Processing:** dotnet11AotReferenceService - 522.82 events/s
- **Fastest API Throughput:** goReferenceService - 1944.94 calls/s
- **Most Stable Event Processing:** pythonReferenceService - CV: 13.5%
- **Most Stable API Throughput:** pythonReferenceService - CV: 11.9%
- **Lowest Average CPU Usage:** rustReferenceService - 23.05%
- **Lowest Peak Memory Usage:** goReferenceService - 22.33 MB

