namespace BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class RequestWriterTests
{
    [Fact]
    public void RequestIsWrittenInOneLine()
    {
        var request = new ExecuteRequest
        {
            Id = 1,
            ConnectionString = "Data Source=\"a b.db\"",
            BaseDirectory = """D:\Work\Sample""",
            Sql = "SELECT '日本'\r\nFROM A\n",
            MaxRows = 1000,
            MaxCellLength = 65535,
            CommandTimeout = 0,
            Plan = PlanMode.None,
            Confirm = ConfirmMode.WithoutWhere,
            ContinueOnError = false
        };

        Assert.Equal(
            """{"protocol":1,"id":1,"connectionString":"Data Source=\"a b.db\"","baseDirectory":"D:\\Work\\Sample","sql":"SELECT '日本'\r\nFROM A\n","maxRows":1000,"maxCellLength":65535,"commandTimeout":0,"plan":"none","confirm":"withoutWhere","continueOnError":false}""",
            RequestWriter.WriteRequest(request));
    }

    [Theory]
    [InlineData(true, """{"id":1,"confirm":true}""")]
    [InlineData(false, """{"id":1,"confirm":false}""")]
    public void AnswerIsWritten(bool confirm, string expected)
    {
        Assert.Equal(expected, RequestWriter.WriteAnswer(new ConfirmAnswer(1, confirm)));
    }
}
