using PerformanceTester.Cli.Ending;
using PerformanceTester.Cli.Testing;
using PerformanceTester.Orchestration;

namespace PerformanceTester.Cli.Tests.Testing;

public sealed class TestOutputTests
{
    private static readonly TestConfiguration Config = Settings.ParseTest(Settings.Defaults);
    private static readonly IReadOnlyList<RunWarning> NoWarnings = [];

    public sealed class DescribeConfiguration
    {
        [Fact]
        public void AGermanCulture_ShowsTheSettingsInTheInvariantCulture()
        {
            IReadOnlyList<string> expected =
            [
                "",
                "{Cyan:=== Performance Test Configuration ===}",
                "{DarkGray:  Events              }10,000",
                "{DarkGray:  API Duration        }30s",
                "{DarkGray:  API Workers         }1",
                "{DarkGray:  Port                }8080",
                "{DarkGray:  Database            }go_db",
                "{DarkGray:  Results Folder      }./test-results",
                "{DarkGray:  Warmup Events       }30,000",
                "{DarkGray:  Warmup API Calls    }60,000",
                "{DarkGray:  Warmup Mode         }Until steady (counts are limits)",
                "{DarkGray:  Inactivity Timeout  }2m",
                "",
                "",
                "{Cyan:=== Running Performance Test ===}",
            ];

            var lines = Cultures.Under(Cultures.German, () => TestOutput.DescribeConfiguration(Config));
            var shown = Shown.ReadTexts(lines);
            Assert.Equal(expected, shown);
        }
    }

    public sealed class DescribeEnding
    {
        [Fact]
        public void TheRunIsMeasured_ShowsTheResultsAndWhereTheReportsAre()
        {
            var report = Reports.BuildMeasured();
            var measured = new TestOutcome.Measured(report, NoWarnings);
            IReadOnlyList<string> expected =
            [
                "",
                "",
                "{Cyan:=== Test Results ===}",
                "{DarkGray:  Service             }goReferenceService",
                "{DarkGray:  Process ID          }4242",
                "{DarkGray:  Total Duration      }41.2s",
                "",
                "{DarkGray:  Publish Throughput  }5262.7 events/sec",
                "{DarkGray:  Consume Throughput  }2519.4 events/sec",
                "",
                "{DarkGray:  API Throughput      }400.0 req/sec",
                "{DarkGray:  Total Requests      }12,000",
                "{DarkGray:  Success Rate        }100.0%",
                "",
                "{DarkGray:  Write Throughput    }200.0 req/sec",
                "{DarkGray:  Write Requests      }6,000",
                "{DarkGray:  Write Success Rate  }100.0%",
                "",
                "{DarkGray:  Peak CPU            }20.5%",
                "{DarkGray:  Peak Memory         }41.3 MB",
                "{DarkGray:  Avg Threads         }10",
                "",
                "{Green:[OK] Reports saved to: ./test-results}",
            ];

            var ending = Cultures.Under(Cultures.German, () => TestOutput.DescribeEnding(measured, Config));
            var shown = Shown.ReadTexts(ending.Lines);
            Assert.Equal(expected, shown);
            Assert.Equal(ExitCode.Success, ending.ExitCode);
        }

        [Fact]
        public void TheWriteApiTestWasAborted_WarnsBeforeWhereTheReportsAreAndExitWith4()
        {
            var writeApi = Reports.WriteApi with { WasAborted = true };
            var measuredReport = Reports.BuildMeasured();
            var results = measuredReport.Results with { Phase4WriteApi = writeApi };
            var report = measuredReport with { Results = results };
            var measured = new TestOutcome.Measured(report, NoWarnings);
            IReadOnlyList<string> expected =
            [
                "{Yellow:[WARN] Write API test aborted after 3 consecutive failed requests}",
                "{Green:[OK] Reports saved to: ./test-results}",
            ];

            var ending = TestOutput.DescribeEnding(measured, Config);
            var shown = Shown.ReadTexts(ending.Lines).TakeLast(2);
            Assert.Equal(expected, shown);
            Assert.Equal(ExitCode.Partial, ending.ExitCode);
        }

        [Fact]
        public void TheServiceUsedNoStepOfTheCpuClock_ShowsThatNoCpuPerUnitCanBeGiven()
        {
            var report = Reports.BuildMeasured();
            var coarse = new RunWarning.CpuTimeCoarse("API test", 0, 10, double.PositiveInfinity);
            IReadOnlyList<RunWarning> warnings = [coarse];
            var measured = new TestOutcome.Measured(report, warnings);
            IReadOnlyList<string> expected =
            [
                "{Yellow:[WARN] API test: the service's CPU time is only 0 steps of the 10 ms CPU clock, too little to give its CPU per unit; run more events or a longer API test for finer CPU figures}",
                "{Green:[OK] Reports saved to: ./test-results}",
            ];

            var ending = TestOutput.DescribeEnding(measured, Config);
            var shown = Shown.ReadTexts(ending.Lines).TakeLast(2);
            Assert.Equal(expected, shown);
        }

        [Fact]
        public void TheServiceUsedOneStepOfTheCpuClock_ShowsOneStep()
        {
            var report = Reports.BuildMeasured();
            var coarse = new RunWarning.CpuTimeCoarse("API test", 1, 10, 200);
            IReadOnlyList<RunWarning> warnings = [coarse];
            var measured = new TestOutcome.Measured(report, warnings);
            IReadOnlyList<string> expected =
            [
                "{Yellow:[WARN] API test: the service's CPU time is only 1 step of the 10 ms CPU clock, so its CPU per unit can be off by up to 200.0 %; run more events or a longer API test for finer CPU figures}",
                "{Green:[OK] Reports saved to: ./test-results}",
            ];

            var ending = TestOutput.DescribeEnding(measured, Config);
            var shown = Shown.ReadTexts(ending.Lines).TakeLast(2);
            Assert.Equal(expected, shown);
        }

        [Fact]
        public void TheRunHasWarnings_ShowsEachBeforeWhereTheReportsAreAndExitWith0()
        {
            var report = Reports.BuildMeasured();
            var coarse = new RunWarning.CpuTimeCoarse("Event test", 40, 10, 5);
            var notStored = new RunWarning.EventsNotAllStored(9998, 10000);
            var unreadable = new RunWarning.K6LinesUnreadable("API test", 3);
            var incomplete = new RunWarning.MonitoringIncomplete("system", "the system couldn't be read: Couldn't read /proc/stat");
            IReadOnlyList<RunWarning> warnings = [coarse, notStored, unreadable, incomplete];
            var measured = new TestOutcome.Measured(report, warnings);
            IReadOnlyList<string> expected =
            [
                "{Yellow:[WARN] Event test: the service's CPU time is only 40 steps of the 10 ms CPU clock, so its CPU per unit can be off by up to 5.0 %; run more events or a longer API test for finer CPU figures}",
                "{Yellow:[WARN] The service stored 9,998 rows for 10,000 events: the comparison won't rank this run}",
                "{Yellow:[WARN] API test: 3 lines of k6's output couldn't be read, so their measurements are missing from the results}",
                "{Yellow:[WARN] The system monitor stopped: the system couldn't be read: Couldn't read /proc/stat; its figures cover only part of the run}",
                "{Green:[OK] Reports saved to: ./test-results}",
            ];

            var ending = Cultures.Under(Cultures.German, () => TestOutput.DescribeEnding(measured, Config));
            var shown = Shown.ReadTexts(ending.Lines).TakeLast(5);
            Assert.Equal(expected, shown);
            Assert.Equal(ExitCode.Success, ending.ExitCode);
        }

        [Fact]
        public void TheApiTestWasAborted_WarnsBeforeWhereTheReportsAreAndExitWith4()
        {
            var api = Reports.Api with { WasAborted = true };
            var measuredReport = Reports.BuildMeasured();
            var results = measuredReport.Results with { Phase3Api = api };
            var report = measuredReport with { Results = results };
            var measured = new TestOutcome.Measured(report, NoWarnings);
            IReadOnlyList<string> expected =
            [
                "{Yellow:[WARN] API test aborted after 3 consecutive failed requests}",
                "{Green:[OK] Reports saved to: ./test-results}",
            ];

            var ending = TestOutput.DescribeEnding(measured, Config);
            var shown = Shown.ReadTexts(ending.Lines).TakeLast(2);
            Assert.Equal(expected, shown);
            Assert.Equal(ExitCode.Partial, ending.ExitCode);
        }

        [Fact]
        public void APhaseFailed_NamesThePhaseAndExitWith3()
        {
            var error = new TestRunError(TestPhase.Setup, "No service found on port 8080 within 00:00:30");
            var failed = new TestOutcome.Failed(error);
            IReadOnlyList<string> expected = ["{Red:[ERROR] Setup failed: No service found on port 8080 within 00:00:30}"];

            var ending = TestOutput.DescribeEnding(failed, Config);
            var shown = Shown.ReadTexts(ending.Lines);
            Assert.Equal(expected, shown);
            Assert.Equal(ExitCode.TestFailed, ending.ExitCode);
        }

        [Fact]
        public void Cancelled_WarnsAndExitWith130()
        {
            var cancelled = new TestOutcome.Cancelled();
            IReadOnlyList<string> expected = ["{Yellow:[WARN] Test cancelled by user}"];

            var ending = TestOutput.DescribeEnding(cancelled, Config);
            var shown = Shown.ReadTexts(ending.Lines);
            Assert.Equal(expected, shown);
            Assert.Equal(ExitCode.Cancelled, ending.ExitCode);
        }
    }

    public sealed class DescribeRejected
    {
        [Fact]
        public void SeveralReasons_ShowsEachOnItsOwnLineAndExitsWith1()
        {
            IReadOnlyList<string> reasons = ["Event count cannot be negative (got: -5)", "Port must be between 1 and 65535 (got: 0)"];
            IReadOnlyList<string> expected =
            [
                "{Red:[ERROR] Event count cannot be negative (got: -5)}",
                "{Red:[ERROR] Port must be between 1 and 65535 (got: 0)}",
            ];

            var ending = TestOutput.DescribeRejected(reasons);
            var shown = Shown.ReadTexts(ending.Lines);
            Assert.Equal(expected, shown);
            Assert.Equal(ExitCode.Error, ending.ExitCode);
        }
    }
}
