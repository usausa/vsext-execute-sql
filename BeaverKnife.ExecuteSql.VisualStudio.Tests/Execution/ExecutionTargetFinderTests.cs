namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.VisualStudio.Documents;

public sealed class ExecutionTargetFinderTests : IDisposable
{
    private const string Connection = """{ "provider": "sqlite", "connectionString": "Data Source=app.db" }""";

    private readonly TempDirectory directory = new();

    private readonly List<ExecutionError> errors = [];

    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public void RequestHasSettings()
    {
        directory.Write(ConfigurationKeys.FileName, $$"""{ "connections": { "dev": {{Connection}} }, "maxRows": 5, "maxCellLength": 6, "commandTimeout": 7 }""");

        var target = ExecutionTargetFinder.Find(directory.Path, errors);
        var request = target?.CreateRequest("SELECT 1");

        Assert.Empty(errors);
        Assert.Equal("dev: app.db", target?.DisplayName);
        Assert.Equal(DatabaseProvider.Sqlite, target?.Provider);
        Assert.Equal(
            ("Data Source=app.db", directory.Path, "SELECT 1", 5, 6, 7, PlanMode.None, ConfirmMode.WithoutWhere, false),
            (request?.ConnectionString, request?.BaseDirectory, request?.Sql, request?.MaxRows, request?.MaxCellLength, request?.CommandTimeout, request?.Plan, request?.Confirm, request?.ContinueOnError));
    }

    [Fact]
    public void ConfirmIsPassed()
    {
        directory.Write(ConfigurationKeys.FileName, """{ "connections": { "prod": { "provider": "sqlite", "connectionString": "Data Source=app.db", "confirm": "changes" } } }""");

        Assert.Equal(ConfirmMode.Changes, ExecutionTargetFinder.Find(directory.Path, errors)?.CreateRequest(string.Empty).Confirm);
    }

    [Fact]
    public void SelectedConnectionIsUsed()
    {
        directory.Write(ConfigurationKeys.FileName, $$"""{ "connections": { "a": {{Connection}}, "b": {{Connection}} } }""");
        directory.Write(ConfigurationKeys.UserFileName, """{ "selectedConnection": "b" }""");

        Assert.Equal("b: app.db", ExecutionTargetFinder.Find(directory.Path, errors)?.DisplayName);
    }

    [Fact]
    public void ConnectionMustBeSelected()
    {
        directory.Write(ConfigurationKeys.FileName, $$"""{ "connections": { "a": {{Connection}}, "b": {{Connection}} } }""");

        AssertFailure($"There are two or more connections. Set 'selectedConnection' in '{Path.Combine(directory.Path, ConfigurationKeys.UserFileName)}' to one of 'a', 'b'.");
    }

    [Fact]
    public void ConnectionIsNeeded()
    {
        var path = directory.Write(ConfigurationKeys.FileName, "{}");

        AssertFailure($"There is no connection. Add one to 'connections' in '{path}'.");
    }

    [Fact]
    public void ConfigurationErrorHasLocation()
    {
        var path = directory.Write(ConfigurationKeys.FileName, "{\n  \"x\": 1\n}");

        Assert.Null(ExecutionTargetFinder.Find(directory.Path, errors));
        Assert.Equal([new ExecutionError(".execute-sql.json: Unknown key 'x'.", new FileLocation(path, 2, 1))], errors);
    }

    [Fact]
    public void MissingVariablesAreShown()
    {
        directory.Write(ConfigurationKeys.FileName, """{ "connections": { "a": { "provider": "sqlite", "connectionString": "Data Source=${env:EXECUTE_SQL_MISSING}" } } }""");

        AssertFailure("The environment variable 'EXECUTE_SQL_MISSING' is not set. If it was added after Visual Studio started, restart Visual Studio.");
    }

    private void AssertFailure(string message)
    {
        Assert.Null(ExecutionTargetFinder.Find(directory.Path, errors));
        Assert.Equal([new ExecutionError(message)], errors);
    }
}
