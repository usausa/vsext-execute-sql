namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class SqliteLockTests
{
    private const string Waiting = """{"event":"message","severity":"info","text":"Waiting for a lock held by another process."}""";

    [Fact]
    public async Task StatementIsExecutedWhenLockIsReleased()
    {
        using var holder = new LockHolder("CREATE TABLE t(a); BEGIN EXCLUSIVE;");

        var result = await RequestClient.RunAsync(
            new SqliteEngine(),
            RequestClient.CreateRequest("INSERT INTO t VALUES (1);", holder.ConnectionString, commandTimeout: 0),
            written: x =>
            {
                if (x == Waiting + "\n")
                {
                    holder.Execute("COMMIT");
                }
            });

        Assert.Equal(0, result.ExitCode);
        Assert.Equal([Waiting, """{"event":"affected","rows":1,"statement":"INSERT"}"""], result.Body);
    }

    [Fact]
    public async Task WaitIsCanceled()
    {
        using var holder = new LockHolder("CREATE TABLE t(a); BEGIN IMMEDIATE;");
        var input = new RequestInput();

        var result = await RequestClient.RunAsync(
            new SqliteEngine(),
            RequestClient.CreateRequest("INSERT INTO t VALUES (1);", holder.ConnectionString, commandTimeout: 0),
            input,
            x =>
            {
                if (x == Waiting + "\n")
                {
                    input.Close();
                }
            });

        Assert.Equal(130, result.ExitCode);
        Assert.Equal([Waiting], result.Body);
        Assert.InRange(Assert.IsType<EndEvent>(result.Events[^1]).ElapsedMs, 800, 4900);
    }
}
