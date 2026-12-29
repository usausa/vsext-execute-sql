namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.VisualStudio.Connections;

public sealed class ExecutionTargetTests
{
    private const string BaseDirectory = @"C:\App";

    private readonly List<ExecutionError> errors = [];

    [Fact]
    public void RequestHasSettings()
    {
        var target = Create("Data Source=app.db", null);
        var request = target?.CreateRequest("SELECT 1", PlanMode.Actual);

        Assert.Empty(errors);
        Assert.Equal("dev: app.db", target?.DisplayName);
        Assert.Equal(DatabaseProvider.Sqlite, target?.Provider);
        Assert.Equal(
            ("Data Source=app.db", BaseDirectory, "SELECT 1", 5, 6, 7, PlanMode.Actual, ConfirmMode.WithoutWhere, false),
            (request?.ConnectionString, request?.BaseDirectory, request?.Sql, request?.MaxRows, request?.MaxCellLength, request?.CommandTimeout, request?.Plan, request?.Confirm, request?.ContinueOnError));
    }

    [Fact]
    public void ConfirmIsPassed()
    {
        Assert.Equal(ConfirmMode.Changes, Create("Data Source=app.db", ConfirmMode.Changes)?.CreateRequest(string.Empty, PlanMode.None).Confirm);
    }

    [Fact]
    public void MissingVariablesAreShown()
    {
        Assert.Null(Create("Data Source=${env:EXECUTE_SQL_MISSING}", null));
        Assert.Equal([new ExecutionError("The environment variable 'EXECUTE_SQL_MISSING' is not set. If it was added after Visual Studio started, restart Visual Studio.")], errors);
    }

    private ExecutionTarget? Create(string connectionString, ConfirmMode? confirm)
    {
        var connection = new ConnectionSettings { Name = "dev", Provider = DatabaseProvider.Sqlite, ConnectionString = connectionString, Confirm = confirm };
        var settings = new ExecutionSettings { Connections = [connection], MaxRows = 5, MaxCellLength = 6, CommandTimeout = 7 };
        return ExecutionTarget.Create(new ConnectionConfiguration(BaseDirectory, settings), connection, errors);
    }
}
