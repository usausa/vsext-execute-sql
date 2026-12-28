namespace BeaverKnife.ExecuteSql.Tools.MySql;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal static class MySqlClient
{
    private const string VariableName = "EXECUTE_SQL_TEST_MYSQL";

    public static Task<RequestResult> RunAsync(string sql, bool continueOnError = false, int commandTimeout = 30, int maxCellLength = 0, string options = "")
    {
        var connectionString = Environment.GetEnvironmentVariable(VariableName);
        Assert.SkipWhen(String.IsNullOrEmpty(connectionString), $"The environment variable '{VariableName}' is not set.");
        var request = RequestClient.CreateRequest(sql, connectionString + options, continueOnError: continueOnError, commandTimeout: commandTimeout, maxCellLength: maxCellLength);
        return RequestClient.RunAsync(new MySqlEngine(), request);
    }

    public static async Task<RequestResult> RunInDatabaseAsync(string sql, bool continueOnError = false, string options = "")
    {
        var name = $"execute_sql_{Guid.NewGuid():N}";
        var result = await RunAsync($"CREATE DATABASE {name}; USE {name}; {sql}", continueOnError, options: options).ConfigureAwait(true);
        await RunAsync($"DROP DATABASE {name};").ConfigureAwait(true);
        return result;
    }
}
