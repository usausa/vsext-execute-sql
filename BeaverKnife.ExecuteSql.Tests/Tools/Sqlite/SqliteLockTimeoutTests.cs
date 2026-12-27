namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class SqliteLockTimeoutTests
{
    [Theory]
    [InlineData(1, """{"event":"error","code":"5","text":"database is locked","line":1,"column":1}""")]
    [InlineData(
        2,
        """{"event":"message","severity":"info","text":"Waiting for a lock held by another process."}""",
        """{"event":"error","code":"5","text":"database is locked","line":1,"column":1}""")]
    public async Task LockIsWaitedForUntilTimeout(int commandTimeout, params string[] body)
    {
        using var holder = new LockHolder("CREATE TABLE t(a); BEGIN IMMEDIATE;");

        var result = await RequestClient.RunAsync(
            new SqliteEngine(),
            RequestClient.CreateRequest("INSERT INTO t VALUES (1);", $"{holder.ConnectionString};Default Timeout=60", commandTimeout: commandTimeout));

        Assert.Equal(body, result.Body);
        Assert.InRange(Assert.IsType<EndEvent>(result.Events[^1]).ElapsedMs, (commandTimeout * 1000) - 200, (commandTimeout * 1000) + 3900);
    }

    [Fact]
    public async Task OutdatedReadIsNotWaitedFor()
    {
        using var holder = new LockHolder("PRAGMA journal_mode = wal; CREATE TABLE t(a); INSERT INTO t VALUES (1);");

        var result = await RequestClient.RunAsync(
            new SqliteEngine(),
            RequestClient.CreateRequest("BEGIN; SELECT a FROM t; INSERT INTO t VALUES (3);", holder.ConnectionString, commandTimeout: 0),
            written: x =>
            {
                if (x.Contains("resultSetEnd", StringComparison.Ordinal))
                {
                    holder.Execute("INSERT INTO t VALUES (2)");
                }
            });

        Assert.Equal(
            [
                """{"event":"error","code":"5","text":"database is locked","line":1,"column":25}""",
                """{"event":"message","severity":"warning","text":"The transaction was rolled back because it was not committed."}"""
            ],
            result.Body.TakeLast(2));
        Assert.Single(result.Events.OfType<MessageEvent>());
    }
}
