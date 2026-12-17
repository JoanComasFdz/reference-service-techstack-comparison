using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Database;

namespace PerformanceTester.Infrastructure.Tests.Database;

public sealed class TruncateStatementTests
{
    [Fact]
    public void For_ShouldTruncateEveryTableQuotedWithCascade()
    {
        string[] tables = ["instrument_status", "kpi"];
        var statement = TruncateStatement.For(tables);
        var expected = new Option<string>.Some("TRUNCATE TABLE \"instrument_status\", \"kpi\" CASCADE");
        Assert.Equal(expected, statement);
    }

    [Fact]
    public void For_WhenThereAreNoTables_ShouldBeNone()
    {
        var statement = TruncateStatement.For([]);
        Assert.IsType<Option<string>.None>(statement);
    }

    [Theory]
    [InlineData("kpi", "\"kpi\"")]
    [InlineData("InstrumentStatus", "\"InstrumentStatus\"")]
    [InlineData("odd\"name", "\"odd\"\"name\"")]
    [InlineData("x\"; DROP TABLE kpi; --", "\"x\"\"; DROP TABLE kpi; --\"")]
    public void QuoteIdentifier_ShouldDoubleEveryQuoteSoTheNameCantEndEarly(string name, string expected)
    {
        var quoted = TruncateStatement.QuoteIdentifier(name);
        Assert.Equal(expected, quoted);
    }
}
