namespace PerformanceTester.Setup.Database;

/// <summary>
/// The SQL that counts a database's rows.
/// </summary>
internal static class CountStatement
{
    /// <summary>
    /// One query that adds up the rows of every table in the <c>public</c> schema, the tables
    /// <see cref="TruncateStatement"/> empties, discovered at run time: <c>query_to_xml</c> runs a
    /// <c>count(*)</c> on each table it is given (<c>%I</c> quotes the name) and the outer query reads the number back.
    /// It returns 0 when there is no table.
    /// </summary>
    public const string AllTables = """
        SELECT COALESCE(SUM((xpath('/row/n/text()', query_to_xml(format('SELECT count(*) AS n FROM %I.%I', schemaname, tablename), false, true, '')))[1]::text::bigint), 0)::bigint
        FROM pg_tables
        WHERE schemaname = 'public'
        """;
}
