namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Protocol;

internal sealed class ExecutionTarget
{
    private readonly ConnectionSettings connection;

    private readonly ExecutionSettings settings;

    private readonly string connectionString;

    private readonly string baseDirectory;

    public ExecutionTarget(ConnectionSettings connection, ExecutionSettings settings, string connectionString, string baseDirectory)
    {
        this.connection = connection;
        this.settings = settings;
        this.connectionString = connectionString;
        this.baseDirectory = baseDirectory;
    }

    public DatabaseProvider Provider => connection.Provider;

    public string DisplayName => $"{connection.Name}: {ConnectionDescription.Create(connectionString)}";

    public ExecuteRequest CreateRequest(string sql) => new()
    {
        Id = 1,
        ConnectionString = connectionString,
        BaseDirectory = baseDirectory,
        Sql = sql,
        MaxRows = settings.MaxRows,
        MaxCellLength = settings.MaxCellLength,
        CommandTimeout = settings.CommandTimeout,
        Plan = PlanMode.None,
        Confirm = connection.Confirm ?? ConfirmMode.WithoutWhere,
        ContinueOnError = false
    };
}
