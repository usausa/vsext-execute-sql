namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class PostgresEngineTests
{
    [Theory]
    [InlineData("Host=db01;Database=sales;Username=a;Password=secret", "db01", "sales")]
    [InlineData("Server=db01;Port=5432", "db01", null)]
    [InlineData("Host=db01;Port=15432", "db01:15432", null)]
    public void TargetIsRead(string connectionString, string dataSource, string? database)
    {
        Assert.Equal(new DatabaseTarget(dataSource, database), new PostgresEngine().GetTarget(connectionString));
    }

    [Theory]
    [InlineData(ConfirmMode.Never, "Host=db01;Password=a;secret=b", "Keyword 3 in the connection string is not supported. Enclose a value that contains ';' in double quotes.")]
    [InlineData(ConfirmMode.Changes, "Host=db01;Password=a;secret=b", "Keyword 3 in the connection string is not supported. Enclose a value that contains ';' in double quotes.")]
    [InlineData(ConfirmMode.Never, "Host=db01;Password=a;secret=", "The connection string is invalid. Enclose a value that contains ';' in double quotes.")]
    [InlineData(ConfirmMode.Never, "Host=db01;Port=secret", "The value of 'port' in the connection string is invalid.")]
    [InlineData(ConfirmMode.Never, "Username=a;Password=secret", "'Host' is not set in the connection string.")]
    [InlineData(ConfirmMode.Changes, "Username=a;Password=secret", "'Host' is not set in the connection string.")]
    public async Task ValueInConnectionStringIsNotShown(ConfirmMode confirm, string connectionString, string text)
    {
        var request = RequestClient.CreateRequest("DELETE FROM t", connectionString, confirm: confirm);

        var result = await RequestClient.RunAsync(new PostgresEngine(), request);

        Assert.Equal(2, result.ExitCode);
        Assert.Equal([$$"""{"event":"error","text":"{{text}}"}"""], result.Body);
    }

    [Fact]
    public async Task FailureOfConnectionIsShown()
    {
        var request = RequestClient.CreateRequest("SELECT 1", "Host=127.0.0.1;Port=1;Username=a;Password=secret;Timeout=5");

        var result = await RequestClient.RunAsync(new PostgresEngine(), request);

        Assert.Equal(2, result.ExitCode);
        var error = Assert.IsType<ErrorEvent>(result.Events[0]);
        Assert.StartsWith("Cannot connect to '127.0.0.1:1'. ", error.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", error.Text, StringComparison.Ordinal);
    }
}
