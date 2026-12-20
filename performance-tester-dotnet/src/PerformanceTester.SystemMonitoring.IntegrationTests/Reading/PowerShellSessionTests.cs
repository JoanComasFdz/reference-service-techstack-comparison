using JoanComasFdz.AssertingThat;
using PerformanceTester.SystemMonitoring.IntegrationTests.Infrastructure;
using PerformanceTester.SystemMonitoring.Reading;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.SystemMonitoring.IntegrationTests.Reading;

/// <summary>
/// Runs a real PowerShell (<c>pwsh</c>, which CI's Ubuntu runners have) as the one long-lived process the monitor asks
/// for each Windows sample. Without <c>pwsh</c> on the PATH, the tests that need it pass without running.
/// </summary>
public sealed class PowerShellSessionTests(ITestOutputHelper output) : IntegrationTest(output)
{
    private const string Pwsh = "pwsh";

    private const string CountingScript = """
        $n = 0
        while ($null -ne [Console]::In.ReadLine()) {
            $n++
            [Console]::Out.WriteLine("answer $n")
        }
        """;

    private static readonly TimeSpan FiveSeconds = TimeSpan.FromSeconds(5);

    private static bool PwshIsInstalled()
    {
        var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        var folders = path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        string[] names = [Pwsh, Pwsh + ".exe"];
        return folders.SelectMany(folder => names.Select(name => Path.Combine(folder, name))).Any(File.Exists);
    }

    [Fact]
    public async Task AskAsync_ShouldAnswerEachQuestionFromTheSameProcess()
    {
        if (!PwshIsInstalled())
        {
            return;
        }

        await using var session = System.CreatePowerShellSession(CountingScript);
        var asserting = Asserting.That(session);
        await asserting.Answers(Pwsh, "answer 1");
        await asserting.Answers(Pwsh, "answer 2");
        await asserting.Answers(Pwsh, "answer 3");
    }

    [Fact]
    public async Task AskAsync_WithTheWindowsScriptOffWindows_ShouldAnswerWithTheError()
    {
        // Get-CimInstance doesn't exist off Windows: the script reports the failure and keeps answering.
        if (!PwshIsInstalled() || OperatingSystem.IsWindows())
        {
            return;
        }

        await using var session = System.CreatePowerShellSession(WindowsQueries.SampleScript);
        var asserting = Asserting.That(session);
        await asserting.AnswersStartingWith(Pwsh, "error|");
        await asserting.AnswersStartingWith(Pwsh, "error|");
    }

    [Fact]
    public async Task AskAsync_WhenPowerShellExits_ShouldFailWithWhatItSaid()
    {
        if (!PwshIsInstalled())
        {
            return;
        }

        await using var session = System.CreatePowerShellSession("[Console]::Error.WriteLine('broken'); exit 3");
        await Asserting.That(session).FailsToAnswer(Pwsh, TimeSpan.FromSeconds(30), "exited: broken");
    }

    [Fact]
    public async Task AskAsync_WhenPowerShellDoesNotAnswerInTime_ShouldStopItAndFail()
    {
        if (!PwshIsInstalled())
        {
            return;
        }

        await using var session = System.CreatePowerShellSession("while ($true) { Start-Sleep -Seconds 1 }");
        await Asserting.That(session).FailsToAnswer(Pwsh, FiveSeconds, "didn't answer within 5s");
    }

    [Fact]
    public async Task AskAsync_WhenPowerShellIsNotInstalled_ShouldFail()
    {
        await using var session = System.CreatePowerShellSession(CountingScript);
        await Asserting.That(session).FailsToAnswer("no-such-powershell-7d", FiveSeconds, "couldn't be started");
    }
}
