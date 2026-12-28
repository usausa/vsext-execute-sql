namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class BatchReaderTests
{
    [Theory]
    [InlineData("SELECT 1; SELECT 2", "SELECT 1; SELECT 2")]
    [InlineData("SELECT 1\nGO\nSELECT 2 -- a\n", "SELECT 1\n", "SELECT 2 -- a\n")]
    [InlineData("SELECT 1\r\n \tgo \r\n\r\nSELECT 2\r\nGO", "SELECT 1\r\n", "\r\nSELECT 2\r\n")]
    [InlineData("SELECT 1\rGO\rSELECT 2", "SELECT 1\r", "\rSELECT 2")]
    [InlineData("GO\nGO\nSELECT 1\nGO\n-- a\nGO\n", "SELECT 1\n")]
    [InlineData("SELECT 1\nGO -- a\nSELECT 2\nGO /* b\nc */\nSELECT 3", "SELECT 1\n", "SELECT 2\n", " /* b\nc */\nSELECT 3")]
    [InlineData("-- a\nGO\n-- b\nSELECT 1", "-- b\nSELECT 1")]
    [InlineData("-- a", new string[0])]
    [InlineData("", new string[0])]
    public void TextIsSplitIntoBatches(string sql, params string[] batches)
    {
        Assert.Equal(batches, Read(sql).Select(static x => x.Text));
    }

    [Theory]
    [InlineData("SELECT 1 GO")]
    [InlineData("SELECT 1\nGO;")]
    [InlineData("SELECT 1\nGO a")]
    [InlineData("SELECT 1\nGO 1 2")]
    [InlineData("SELECT 1\nGO 1.5")]
    [InlineData("SELECT 1\nGO -1")]
    [InlineData("SELECT 1\nGO, 2")]
    [InlineData("SELECT 1\nGOTO a")]
    [InlineData("SELECT 1\n[GO]\n")]
    [InlineData("SELECT 1 /* a\n */ GO\n")]
    [InlineData("SELECT '\nGO\n'")]
    [InlineData("SELECT 1 /* /* */\nGO\n*/")]
    public void OtherTextIsNotSeparator(string sql)
    {
        Assert.Equal(sql, Assert.Single(Read(sql)).Text);
    }

    [Theory]
    [InlineData("a\nGO 3 -- 5\nb", 3, 1)]
    [InlineData("a\nGO 0\nb\nGO 2", 2)]
    [InlineData("a\nGO 99999999999", Int32.MaxValue)]
    public void CountIsRead(string sql, params int[] counts)
    {
        Assert.Equal(counts, Read(sql).Select(static x => x.Count));
    }

    [Fact]
    public void PositionIsInWholeText()
    {
        var unit = Read("SELECT 1\nGO\n-- a\n  SELECT x")[1];

        Assert.Equal((4, 3), (unit.CreateError(null, "a").Line, unit.CreateError(null, "a").Column));
        Assert.Equal((4, 10), (unit.CreateError(null, "a", 14).Line, unit.CreateError(null, "a", 14).Column));
    }

    private static IReadOnlyList<ExecutionUnit> Read(string sql) => BatchReader.Read(sql);
}
