namespace BeaverKnife.ExecuteSql.Tools;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal static class RequestClient
{
    public static ExecuteRequest CreateRequest(string sql, string connectionString = "Data Source=:memory:", string baseDirectory = "", PlanMode plan = PlanMode.None, bool continueOnError = false, int commandTimeout = 1, int maxRows = 0, int maxCellLength = 0, ConfirmMode confirm = ConfirmMode.Never) => new()
    {
        Id = 7,
        ConnectionString = connectionString,
        BaseDirectory = baseDirectory,
        Sql = sql,
        MaxRows = maxRows,
        MaxCellLength = maxCellLength,
        CommandTimeout = commandTimeout,
        Plan = plan,
        Confirm = confirm,
        ContinueOnError = continueOnError
    };

    public static async Task<RequestResult> RunAsync(IDatabaseEngine engine, ExecuteRequest request, RequestInput? input = null, Action<string>? written = null, Action<string>? changeDirectory = null)
    {
        input ??= new RequestInput();
        await input.WriteAsync(RequestWriter.WriteRequest(request) + "\n").ConfigureAwait(true);
        var client = new CliClient
        {
            OpenInput = input.Open,
            CreateOutput = () => new NotifyingStream(written ?? (static _ => { })),
            ChangeDirectory = changeDirectory ?? (static _ => { })
        };
        return await RunAsync(engine, client).ConfigureAwait(true);
    }

    public static async Task<RequestResult> RunAsync(IDatabaseEngine engine, CliClient client)
    {
        var result = await client.RunAsync(engine, "request").ConfigureAwait(true);
        Assert.Equal(string.Empty, result.Error);
        return new RequestResult(result.ExitCode, ReadEvents(result.Output));
    }

    public static List<ExecutionEvent> ReadEvents(string output)
    {
        Assert.EndsWith("\n", output, StringComparison.Ordinal);
        return output[..^1].Split('\n').Select(static x => EventReader.Read(x)!).ToList();
    }
}
