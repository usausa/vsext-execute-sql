namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.VisualStudio.Documents;
using BeaverKnife.ExecuteSql.VisualStudio.Execution;

public sealed class ConfigurationLoaderTests : IDisposable
{
    private readonly TempDirectory directory = new();

    private readonly List<ExecutionError> errors = [];

    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public void ConfigurationIsFound()
    {
        directory.Write(ConfigurationKeys.FileName, """{ "connections": { "a": { "provider": "sqlite", "connectionString": "Data Source=app.db" } } }""");

        var configuration = Load();

        Assert.Empty(errors);
        Assert.Equal((directory.Path, "a", 0), (configuration?.Directory, configuration?.Settings.Connections[0].Name, configuration?.SelectedIndex));
    }

    [Fact]
    public void ConnectionIsNeeded()
    {
        var path = directory.Write(ConfigurationKeys.FileName, "{}");

        Assert.Null(Load());
        Assert.Equal([new ExecutionError($"There is no connection. Add one to 'connections' in '{path}'.")], errors);
    }

    [Fact]
    public void ConfigurationErrorHasLocation()
    {
        var path = directory.Write(ConfigurationKeys.FileName, "{\n  \"x\": 1\n}");

        Assert.Null(Load());
        Assert.Equal([new ExecutionError(".execute-sql.json: Unknown key 'x'.", new FileLocation(path, 2, 1))], errors);
    }

    private ConnectionConfiguration? Load() =>
        ConfigurationLoader.Load(Path.Combine(directory.Path, "query.sql"), errors);
}
