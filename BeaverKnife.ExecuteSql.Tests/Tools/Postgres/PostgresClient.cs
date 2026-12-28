namespace BeaverKnife.ExecuteSql.Tools.Postgres;

internal static class PostgresClient
{
    private const string VariableName = "EXECUTE_SQL_TEST_POSTGRES";

    public static Task<RequestResult> RunAsync(string sql, bool continueOnError = false, int commandTimeout = 30, int maxRows = 0, int maxCellLength = 0, RequestInput? input = null, Action<string>? written = null)
    {
        var connectionString = Environment.GetEnvironmentVariable(VariableName);
        Assert.SkipWhen(String.IsNullOrEmpty(connectionString), $"The environment variable '{VariableName}' is not set.");
        var request = RequestClient.CreateRequest(sql, connectionString, continueOnError: continueOnError, commandTimeout: commandTimeout, maxRows: maxRows, maxCellLength: maxCellLength);
        return RequestClient.RunAsync(new PostgresEngine(), request, input, written);
    }
}
