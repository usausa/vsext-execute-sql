namespace BeaverKnife.ExecuteSql.Tools.MySql;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class MySqlEngineTests
{
    [Theory]
    [InlineData("Server=db01;Database=sales;User ID=a;Password=secret", "db01", "sales")]
    [InlineData("Host=db01;Port=3306", "db01", null)]
    [InlineData("Server=db01;Port=13306", "db01:13306", null)]
    public void TargetIsRead(string connectionString, string dataSource, string? database)
    {
        Assert.Equal(new DatabaseTarget(dataSource, database), new MySqlEngine().GetTarget(connectionString));
    }

    [Theory]
    [InlineData(ConfirmMode.Never, "Server=db01;Password=a;secret=b", "Keyword 3 in the connection string is not supported. Enclose a value that contains ';' in double quotes.")]
    [InlineData(ConfirmMode.Changes, "Server=db01;Password=a;secret=b", "Keyword 3 in the connection string is not supported. Enclose a value that contains ';' in double quotes.")]
    [InlineData(ConfirmMode.Never, "Server=db01;Port=secret", "The value of 'port' in the connection string is invalid.")]
    [InlineData(ConfirmMode.Never, "User ID=a;Password=secret", "'Server' is not set in the connection string.")]
    public async Task ValueInConnectionStringIsNotShown(ConfirmMode confirm, string connectionString, string text)
    {
        var request = RequestClient.CreateRequest("DELETE FROM t", connectionString, confirm: confirm);

        var result = await RequestClient.RunAsync(new MySqlEngine(), request);

        Assert.Equal(2, result.ExitCode);
        Assert.Equal([$$"""{"event":"error","text":"{{text}}"}"""], result.Body);
    }

    [Fact]
    public async Task FailureOfConnectionIsShown()
    {
        var request = RequestClient.CreateRequest("SELECT 1", "Server=127.0.0.1;Port=1;User ID=a;Password=secret;Connection Timeout=5");

        var result = await RequestClient.RunAsync(new MySqlEngine(), request);

        Assert.Equal(2, result.ExitCode);
        var error = Assert.IsType<ErrorEvent>(result.Events[0]);
        Assert.StartsWith("Cannot connect to '127.0.0.1:1'. ", error.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", error.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RefusedLoginHasCode()
    {
        var result = await MySqlClient.RunAsync("SELECT 1", options: ";User ID=execute_sql_nobody;Password=secret");

        Assert.Equal(2, result.ExitCode);
        var error = Assert.IsType<ErrorEvent>(result.Events[0]);
        Assert.Equal("1045", error.Code);
        Assert.Contains("Access denied for user 'execute_sql_nobody'", error.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", error.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData(";Convert Zero Datetime=true;Treat Tiny As Boolean=true;Allow User Variables=false")]
    [InlineData(";GuidFormat=Char36")]
    [InlineData(";Old Guids=true")]
    public async Task OptionsInConnectionStringDoNotChangeValues(string options)
    {
        const string Sql = """
            SET sql_mode = '';
            CREATE TEMPORARY TABLE t (a date, b char(36), c binary(16), d tinyint(1));
            INSERT INTO t VALUES ('0000-00-00', 'not a guid, but it has 36 characters', x'000102030405060708090A0B0C0D0E0F', 5);
            SET @a = 'b';
            SELECT @a, t.* FROM t;
            """;

        var result = await MySqlClient.RunInDatabaseAsync(Sql, options: options);

        Assert.Equal([["b", "0000-00-00", "not a guid, but it has 36 characters", "0x000102030405060708090A0B0C0D0E0F", "5"]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
        Assert.Equal(["date", "char(36)", "binary(16)", "tinyint(1)"], Assert.Single(result.Events.OfType<ResultSetEvent>()).Columns.Skip(1).Select(static x => x.Type));
    }
}
