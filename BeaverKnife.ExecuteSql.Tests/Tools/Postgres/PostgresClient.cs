namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal static class PostgresClient
{
    private const string VariableName = "EXECUTE_SQL_TEST_POSTGRES";

    public static Task<RequestResult> RunAsync(string sql, bool continueOnError = false, int commandTimeout = 30, int maxRows = 0, int maxCellLength = 0, ConfirmMode confirm = ConfirmMode.Never, string options = "", RequestInput? input = null, Action<string>? written = null)
    {
        var connectionString = Environment.GetEnvironmentVariable(VariableName);
        Assert.SkipWhen(String.IsNullOrEmpty(connectionString), $"The environment variable '{VariableName}' is not set.");
        var request = RequestClient.CreateRequest(sql, connectionString + options, continueOnError: continueOnError, commandTimeout: commandTimeout, maxRows: maxRows, maxCellLength: maxCellLength, confirm: confirm);
        return RequestClient.RunAsync(new PostgresEngine(), request, input, written);
    }
}
