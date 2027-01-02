using PerformanceTester.EventPublishing;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Payloads;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventPublishing.IntegrationTests.Infrastructure;

/// <summary>
/// The reference service's events, as its profile names them: the exchange, the event the tests publish and the one a
/// service publishes back. Values that are valid by construction, so they parse.
/// </summary>
public static class ReferenceEvents
{
    /// <summary>The exchange both kinds of events go through.</summary>
    public static ExchangeName Exchange { get; } = ExchangeName.Parse("referenceservice.comparison").OrThrow();

    /// <summary>The routing key of the event the tests publish.</summary>
    public static RoutingKey StatusChanged { get; } = RoutingKey.Parse("instrument.status.changed").OrThrow();

    /// <summary>The routing key of the event a service publishes back for each one it processed.</summary>
    public static RoutingKey KpiUpdated { get; } = RoutingKey.Parse("instrumentstatus.kpi.updated").OrThrow();

    /// <summary>A status change of one of 999 devices, with an id of its own: every call publishes the same sequence.</summary>
    public static EventMessage StatusChange { get; } = BuildStatusChange();

    private static EventMessage BuildStatusChange()
    {
        const string Body = """{"id":"{{id}}","data":{"deviceId":"DEVICE-{{cycle:999}}","previousStatus":"{{pick:IDLE,RUNNING,ERROR}}","currentStatus":"{{pick:RUNNING,ERROR,IDLE}}"}}""";
        var template = PayloadTemplate.Parse(Body).OrThrow();
        return new EventMessage(StatusChanged, template);
    }
}
