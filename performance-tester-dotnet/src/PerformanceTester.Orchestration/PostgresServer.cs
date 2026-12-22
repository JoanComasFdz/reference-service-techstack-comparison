using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Orchestration;

/// <summary>
/// The PostgreSQL server Setup connects to, to find, count and clear the service's rows. Its parts, from which
/// <see cref="ServiceCollectionExtensions.AddOrchestration"/> builds the connection string, so a caller never needs
/// Setup's value objects. Shows the password as <c>***</c>.
/// </summary>
/// <param name="Host">The server's host.</param>
/// <param name="Port">The server's port.</param>
/// <param name="Database">The database to connect to first (the service's own database is named by the run).</param>
/// <param name="Username">The user.</param>
/// <param name="Password">The user's password.</param>
public sealed record PostgresServer(HostName Host, Port Port, DatabaseName Database, Username Username, Password Password);
