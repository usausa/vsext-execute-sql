namespace BeaverKnife.ExecuteSql.Tools;

using System.Text;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Commands;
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
        using var output = new MemoryStream();
        var environment = new CliEnvironment(
            TextWriter.Null,
            TextWriter.Null,
            () => new MemoryStream(Encoding.UTF8.GetBytes(input)),
            () => output,
            changeDirectory ?? (static _ => { }));
        var exitCode = await new CliApplication("Test.", engine, environment).RunAsync(["request"], TestContext.Current.CancellationToken).ConfigureAwait(true);
        return new RequestResult(exitCode, ReadEvents(Encoding.UTF8.GetString(output.ToArray())));
    }

    public static List<ExecutionEvent> ReadEvents(string output)
    {
        Assert.EndsWith("\n", output, StringComparison.Ordinal);
        return output[..^1].Split('\n').Select(static x => EventReader.Read(x)!).ToList();
    }
}
