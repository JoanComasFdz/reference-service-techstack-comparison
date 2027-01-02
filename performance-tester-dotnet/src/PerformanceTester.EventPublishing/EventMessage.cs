using PerformanceTester.Infrastructure.Payloads;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventPublishing;

/// <summary>
/// The event a publish run sends, many times: its routing key, and its body as a template filled in for each event.
/// </summary>
/// <param name="RoutingKey">The routing key every event is published with, such as <c>instrument.status.changed</c>.</param>
/// <param name="Body">The body, rendered for each event: <c>{{seq}}</c> is its number in the run, from 0.</param>
public sealed record EventMessage(RoutingKey RoutingKey, PayloadTemplate Body);
