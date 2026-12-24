using PerformanceTester.Functional;
using PerformanceTester.Setup.Database;

namespace PerformanceTester.Setup.Tests.Database;

public sealed class TruncateStatementTests
{
    public sealed class Write
    {
        [Fact]
        public void SomeTables_TruncatesEachQuotedWithCascade()
        {
            string[] tables = ["instrument_status", "kpi"];
            var statement = TruncateStatement.Write(tables);
            var expected = new Option<string>.Some("TRUNCATE TABLE \"instrument_status\", \"kpi\" CASCADE");
            Assert.Equal(expected, statement);
        }

        [Fact]
        public void NoTables_IsNone()
        {
            var statement = TruncateStatement.Write([]);
            Assert.IsType<Option<string>.None>(statement);
        }
    }

    public sealed class QuoteIdentifier
    {
        [Theory]
        [InlineData("kpi", "\"kpi\"")]
        [InlineData("InstrumentStatus", "\"InstrumentStatus\"")]
        [InlineData("odd\"name", "\"odd\"\"name\"")]
        [InlineData("x\"; DROP TABLE kpi; --", "\"x\"\"; DROP TABLE kpi; --\"")]
        public void QuoteInTheName_IsDoubledSoTheNameCantEndEarly(string name, string expected)
        {
            var quoted = TruncateStatement.QuoteIdentifier(name);
            Assert.Equal(expected, quoted);
        }
    }
}
