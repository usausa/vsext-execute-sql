namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using BeaverKnife.ExecuteSql.Core.Protocol;

using Microsoft.Data.SqlClient;

internal static class SqlServerClient
{
    private const string VariableName = "EXECUTE_SQL_TEST_SQLSERVER";

    public static bool IsAvailable => !String.IsNullOrEmpty(Environment.GetEnvironmentVariable(VariableName));

    public static Task<RequestResult> RunAsync(string sql, bool continueOnError = false, int commandTimeout = 30, int maxRows = 0, int maxCellLength = 0, RequestInput? input = null, Action<string>? written = null, PlanMode plan = PlanMode.None, Action<SqlConnectionStringBuilder>? configure = null)
    {
        Assert.SkipUnless(IsAvailable, $"The environment variable '{VariableName}' is not set.");
        var builder = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable(VariableName));
        configure?.Invoke(builder);
        var request = RequestClient.CreateRequest(sql, builder.ConnectionString, plan: plan, continueOnError: continueOnError, commandTimeout: commandTimeout, maxRows: maxRows, maxCellLength: maxCellLength);
        return RequestClient.RunAsync(new SqlServerEngine(), request, input, written);
    }
}
