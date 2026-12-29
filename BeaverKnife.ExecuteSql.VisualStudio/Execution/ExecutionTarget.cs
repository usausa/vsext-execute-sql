namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.VisualStudio.Connections;

internal sealed class ExecutionTarget
{
    private readonly ConnectionSettings connection;

    private readonly ExecutionSettings settings;

    private readonly string connectionString;

    private readonly string baseDirectory;

    private ExecutionTarget(ConnectionSettings connection, ExecutionSettings settings, string connectionString, string baseDirectory)
    {
        this.connection = connection;
        this.settings = settings;
        this.connectionString = connectionString;
        this.baseDirectory = baseDirectory;
    }

    public static ExecutionTarget? Create(ConnectionConfiguration configuration, ConnectionSettings connection, List<ExecutionError> errors)
    {
        if (ConnectionStringExpander.Expand(connection.ConnectionString, out var missingVariables) is { } connectionString)
        {
            return new ExecutionTarget(connection, configuration.Settings, connectionString, configuration.Directory);
        }

        errors.AddRange(missingVariables.Select(static x => new ExecutionError($"The environment variable '{x}' is not set. If it was added after Visual Studio started, restart Visual Studio.")));
        return null;
    }

    public DatabaseProvider Provider => connection.Provider;

    public string DisplayName => $"{connection.Name}: {ConnectionDescription.Create(connectionString)}";

    public ExecuteRequest CreateRequest(string sql, PlanMode plan) => new()
    {
        Id = 1,
        ConnectionString = connectionString,
        BaseDirectory = baseDirectory,
        Sql = sql,
        MaxRows = settings.MaxRows,
        MaxCellLength = settings.MaxCellLength,
        CommandTimeout = settings.CommandTimeout,
        Plan = plan,
        Confirm = connection.Confirm ?? ConfirmMode.WithoutWhere,
        ContinueOnError = false
    };
}
