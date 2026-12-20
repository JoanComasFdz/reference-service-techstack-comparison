namespace PerformanceTester.ApiLoadTesting.IntegrationTests.Infrastructure;

/// <summary>A client opening or closing a connection to <see cref="TestHttpServer"/>.</summary>
public enum ConnectionEvent
{
    Opened,
    Closed,
}
