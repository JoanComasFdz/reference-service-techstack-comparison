using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.Database;

/// <summary>
/// The SQL that empties a database's tables.
/// </summary>
internal static class TruncateStatement
{
    /// <summary>The query that lists the tables to empty: every table in the <c>public</c> schema.</summary>
    public const string ListTables = "SELECT tablename FROM pg_tables WHERE schemaname = 'public' ORDER BY tablename";

    /// <summary>
    /// <c>TRUNCATE TABLE … CASCADE</c> for <paramref name="tables"/>, each a quoted identifier, or <c>None</c> when
    /// there are none (an empty database, before the service has created its schema).
    /// </summary>
    public static Option<string> For(IReadOnlyList<string> tables)
    {
        if (tables.Count == 0)
        {
            return new Option<string>.None();
        }

        var quoted = tables.Select(QuoteIdentifier);
        var statement = $"TRUNCATE TABLE {string.Join(", ", quoted)} CASCADE";
        return new Option<string>.Some(statement);
    }

    /// <summary>
    /// <paramref name="name"/> as a PostgreSQL quoted identifier: in double quotes, with any double quote doubled, so
    /// a table name can't end the identifier early.
    /// </summary>
    public static string QuoteIdentifier(string name)
    {
        var escaped = name.Replace("\"", "\"\"");
        return $"\"{escaped}\"";
    }
}
