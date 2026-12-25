namespace BeaverKnife.ExecuteSql.Tools;

using System.Text;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal static class RequestClient
{
    public static ExecuteRequest CreateRequest(string sql, string connectionString = "Data Source=:memory:", string baseDirectory = "", PlanMode plan = PlanMode.None, bool continueOnError = false) => new()
    {
        Id = 7,
        ConnectionString = connectionString,
        BaseDirectory = baseDirectory,
        Sql = sql,
        MaxRows = 0,
        MaxCellLength = 0,
        CommandTimeout = 1,
        Plan = plan,
        Confirm = ConfirmMode.Never,
        ContinueOnError = continueOnError
    };

    public static Task<RequestResult> RunAsync(IDatabaseEngine engine, ExecuteRequest request, Action<string>? changeDirectory = null) =>
        RunAsync(engine, RequestWriter.WriteRequest(request) + "\n", changeDirectory);

    public static async Task<RequestResult> RunAsync(IDatabaseEngine engine, string input, Action<string>? changeDirectory = null)
    {
        var client = new CliClient { Input = Encoding.UTF8.GetBytes(input), ChangeDirectory = changeDirectory ?? (static _ => { }) };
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
