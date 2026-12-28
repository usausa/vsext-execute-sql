namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

internal static class SqlServerClient
{
    private const string VariableName = "EXECUTE_SQL_TEST_SQLSERVER";

    public static Task<RequestResult> RunAsync(string sql, bool continueOnError = false, int commandTimeout = 30, int maxRows = 0, int maxCellLength = 0, RequestInput? input = null, Action<string>? written = null)
    {
        var connectionString = Environment.GetEnvironmentVariable(VariableName);
        Assert.SkipWhen(String.IsNullOrEmpty(connectionString), $"The environment variable '{VariableName}' is not set.");
        var request = RequestClient.CreateRequest(sql, connectionString, continueOnError: continueOnError, commandTimeout: commandTimeout, maxRows: maxRows, maxCellLength: maxCellLength);
        return RequestClient.RunAsync(new SqlServerEngine(), request, input, written);
    }
}
