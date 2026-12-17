using Npgsql;
using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// A PostgreSQL connection string to the server, such as <c>Host=localhost;Username=admin;Password=…</c>. Always one
/// Npgsql accepts. Shows itself with the password masked, so it can be logged.
/// </summary>
internal sealed record PostgresConnectionString : NonEmptyString
{
    private PostgresConnectionString(string value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is empty or not a connection string Npgsql accepts.
    /// </summary>
    public static Result<PostgresConnectionString, string> Parse(string value) =>
        from nonEmpty in Parse(value, "PostgreSQL connection string", v => new PostgresConnectionString(v))
        from accepted in RequireNpgsqlFormat(nonEmpty)
        select accepted;

    /// <summary>The same server, user and options, connected to <paramref name="databaseName"/>.</summary>
    public string ForDatabase(DatabaseName databaseName)
    {
        var builder = new NpgsqlConnectionStringBuilder(Value) { Database = databaseName.Value };
        return builder.ConnectionString;
    }

    /// <summary>The connection string with the password, if any, replaced by <c>***</c>.</summary>
    protected override string Shown
    {
        get
        {
            var builder = new NpgsqlConnectionStringBuilder(Value);
            if (!string.IsNullOrEmpty(builder.Password))
            {
                builder.Password = "***";
            }

            return builder.ConnectionString;
        }
    }

    private static Result<PostgresConnectionString, string> RequireNpgsqlFormat(PostgresConnectionString candidate)
    {
        try
        {
            _ = new NpgsqlConnectionStringBuilder(candidate.Value);
            return new Result<PostgresConnectionString, string>.Success(candidate);
        }
        catch (ArgumentException)
        {
            // The message would quote the value, which may hold a password.
            return new Result<PostgresConnectionString, string>.Failure(
                "PostgreSQL connection string is not in a format Npgsql accepts");
        }
    }
}
