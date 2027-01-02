using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventConsuming;

/// <summary>
/// The events the consumer counts: the ones the service under test publishes after processing each event it is sent.
/// </summary>
/// <param name="Exchange">The exchange the service publishes them to.</param>
/// <param name="RoutingKey">Their routing key, such as <c>instrumentstatus.kpi.updated</c>.</param>
public sealed record ServiceEvents(ExchangeName Exchange, RoutingKey RoutingKey);
