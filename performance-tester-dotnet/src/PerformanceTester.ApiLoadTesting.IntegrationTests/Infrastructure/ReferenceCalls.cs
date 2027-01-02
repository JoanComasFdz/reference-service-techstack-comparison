using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Payloads;

namespace PerformanceTester.ApiLoadTesting.IntegrationTests.Infrastructure;

/// <summary>
/// The reference service's two API calls, as its profile describes them, at a URL of the test's. Values that are
/// valid by construction, so they parse.
/// </summary>
public static class ReferenceCalls
{
    private const string StatusChangeBody = """{"id":"{{id}}","type":"instrument.status.changed","data":{"deviceId":"DEVICE-{{cycle:999}}","previousStatus":"{{pick:IDLE,RUNNING}}","currentStatus":"{{pick:RUNNING,IDLE}}","timestamp":"{{now}}"}}""";

    private static readonly PayloadTemplate StatusChange = PayloadTemplate.Parse(StatusChangeBody).OrThrow();
    private static readonly ExpectedStatus Ok = ExpectedStatus.Parse(200).OrThrow();
    private static readonly ExpectedStatus Created = ExpectedStatus.Parse(201).OrThrow();
    private static readonly ResponseField Id = ResponseField.Parse("id").OrThrow();

    /// <summary>The read test: <c>GET</c> <paramref name="url"/>, expecting 200.</summary>
    public static LoadRequest Read(TargetUrl url)
    {
        var noBody = new Option<PayloadTemplate>.None();
        var noField = new Option<ResponseField>.None();
        var call = new ApiCall(HttpMethod.Get, url, noBody, Ok, noField);
        return new LoadRequest.Read(call);
    }

    /// <summary>The write test: <c>POST</c> a status change to <paramref name="url"/>, expecting 201 and the new row's <c>id</c>.</summary>
    public static LoadRequest Write(TargetUrl url)
    {
        var body = new Option<PayloadTemplate>.Some(StatusChange);
        var field = new Option<ResponseField>.Some(Id);
        var call = new ApiCall(HttpMethod.Post, url, body, Created, field);
        return new LoadRequest.Write(call);
    }
}
