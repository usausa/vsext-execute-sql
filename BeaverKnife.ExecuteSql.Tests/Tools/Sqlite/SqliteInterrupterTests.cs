namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using Microsoft.Data.Sqlite;

public sealed class SqliteInterrupterTests
{
    [Fact]
    public async Task InterruptIsRepeatedUntilStatementStarts()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await using var connectionScope = connection.ConfigureAwait(true);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(true);
        command.CommandText = "WITH RECURSIVE n(a) AS (SELECT 1 UNION ALL SELECT a + 1 FROM n WHERE a < 20000000) SELECT count(*) FROM n";
        var interrupter = new SqliteInterrupter(connection.Handle!, new CancellationToken(true));
        await using var interrupterScope = interrupter.ConfigureAwait(true);
        await Task.Delay(200, TestContext.Current.CancellationToken);

        var exception = await Assert.ThrowsAsync<SqliteException>(() => command.ExecuteScalarAsync(TestContext.Current.CancellationToken));

        Assert.Equal(9, exception.SqliteErrorCode);
    }
}
