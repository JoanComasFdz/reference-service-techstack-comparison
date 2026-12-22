# Recorded k6 output

`k6-read-2vus-2s.json.gz` is what k6 v2.4.0 wrote with `--out json=…` for the tester's read script (`K6Script`, read
request, 2 virtual users, 2 s, no failure limit) against a small HTTP server that counted every request it received
(664) and answered each fifth with 500, the others with 200 after about 4 ms. `k6-read-2vus-2s.summary.json` is k6's
own end-of-test summary of the same run. `RecordedK6OutputTests` checks that the tester's reading of the file agrees
with both.

To record it again (after a k6 upgrade that changes the output format, for example), run the script `K6Script` renders
with those settings against such a server:

```sh
K6_NO_USAGE_REPORT=true k6 run --quiet \
  --out json=k6-read-2vus-2s.json.gz \
  --summary-trend-stats "avg,min,med,max,p(95),p(99)" \
  --summary-export k6-read-2vus-2s.summary.json \
  script.js
```

Then update the server's count in `RecordedK6OutputTests`.
