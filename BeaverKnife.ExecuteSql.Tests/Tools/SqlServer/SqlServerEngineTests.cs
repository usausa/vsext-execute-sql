namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class SqlServerEngineTests
{
    [Theory]
    [InlineData("Server=db01;Database=Sales;User ID=a;Password=secret", "db01", "Sales")]
    [InlineData("Data Source=(localdb)\\a", "(localdb)\\a", null)]
    public void TargetIsRead(string connectionString, string dataSource, string? database)
    {
        Assert.Equal(new DatabaseTarget(dataSource, database), new SqlServerEngine().GetTarget(connectionString));
    }

    [Theory]
    [InlineData(ConfirmMode.Never)]
    [InlineData(ConfirmMode.Changes)]
    public async Task ValueInConnectionStringIsNotShown(ConfirmMode confirm)
    {
        var request = RequestClient.CreateRequest("DELETE FROM t", "Server=db01;Password=a;secret=b", confirm: confirm);

        var result = await RequestClient.RunAsync(new SqlServerEngine(), request);

        Assert.Equal(2, result.ExitCode);
        Assert.Equal(["""{"event":"error","text":"Keyword 3 in the connection string is not supported. Enclose a value that contains ';' in double quotes."}"""], result.Body);
    }

    [Fact]
    public async Task FailureOfConnectionIsShown()
    {
        var request = RequestClient.CreateRequest("SELECT 1", "Server=tcp:127.0.0.1,1;User ID=a;Password=secret;Connect Timeout=5;ConnectRetryCount=0");

        var result = await RequestClient.RunAsync(new SqlServerEngine(), request);

        Assert.Equal(2, result.ExitCode);
        var error = Assert.IsType<ErrorEvent>(result.Events[0]);
        Assert.StartsWith("Cannot connect to 'tcp:127.0.0.1,1'. ", error.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", error.Text, StringComparison.Ordinal);
    }
}
