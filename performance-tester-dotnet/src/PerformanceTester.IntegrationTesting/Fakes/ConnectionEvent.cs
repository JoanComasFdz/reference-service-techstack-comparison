namespace PerformanceTester.IntegrationTesting.Fakes;

/// <summary>A client opening or closing a connection to <see cref="FakeReferenceService"/>.</summary>
public enum ConnectionEvent
{
    Opened,
    Closed,
}
