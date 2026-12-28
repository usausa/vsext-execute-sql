namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class BatchErrorTests
{
    [Theory]
    [InlineData("SELECT 1\nGO\n-- a\nSELECT 1\nSELECT 2", 1, 1, 3, null)]
    [InlineData("SELECT 1\nGO\n-- a\nSELECT 1\nSELECT 2", 1, 3, 5, null)]
    [InlineData("SELECT 1\r\nGO\r\n-- a\r\nSELECT 1\r\nSELECT 2", 1, 2, 4, null)]
    [InlineData("SELECT 1\rSELECT 2\nSELECT 3", 0, 2, 3, null)]
    [InlineData("SELECT 1\nGO\n-- a\n  SELECT 1", 1, 0, 4, 3)]
    [InlineData("SELECT 1\nGO\n-- a\n  SELECT 1", 1, 9, 4, 3)]
    public void LineIsInSource(string sql, int index, int line, int expectedLine, int? expectedColumn)
    {
        var error = BatchError.Create(BatchReader.Read(sql)[index], 102, "a", string.Empty, line);

        Assert.Equal(new ErrorEvent("102", "a") { Line = expectedLine, Column = expectedColumn }, error);
    }

    [Theory]
    [InlineData("SELECT 1\n\nEXEC p", 1, 1, "a (procedure 'dbo.p', line 3)")]
    [InlineData("\nCREATE PROCEDURE p AS\nSELECT", 3, null, "a")]
    [InlineData("\nCREATE OR ALTER PROC p AS\nSELECT", 3, null, "a")]
    [InlineData("\nCREATE TABLE p (a int)", 2, 1, "a (procedure 'dbo.p', line 3)")]
    public void LineInProcedureIsShownInText(string sql, int line, int? column, string text)
    {
        var error = BatchError.Create(BatchReader.Read(sql)[0], 0, "a", "dbo.p", 3);

        Assert.Equal(new ErrorEvent(null, text) { Line = line, Column = column }, error);
    }
}
