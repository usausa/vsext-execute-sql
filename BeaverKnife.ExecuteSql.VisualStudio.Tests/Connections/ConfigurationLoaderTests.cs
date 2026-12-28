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
        Assert.Equal([new ExecutionError($"There is no connection. Add one to 'connections' in '{path}'.", new FileLocation(path, 1, 1), ErrorAction.OpenFile)], errors);
    }

    [Fact]
    public void UserFileIsOpenedWithoutSharedFile()
    {
        var path = directory.Write(ConfigurationKeys.UserFileName, "{}");

        Assert.Null(Load());
        Assert.Equal(path, Assert.Single(errors).Location?.Path);
    }

    [Fact]
    public void MissingFileCanBeCreated()
    {
        Assert.Null(Load());
        Assert.Equal([new ExecutionError($"No configuration file was found in '{directory.Path}' or its parent directories.", Action: ErrorAction.CreateConfiguration)], errors);
    }

    [Fact]
    public void ConfigurationErrorHasLocation()
    {
        var path = directory.Write(ConfigurationKeys.FileName, "{\n  \"x\": 1\n}");

        Assert.Null(Load());
        Assert.Equal([new ExecutionError(".execute-sql.json: Unknown key 'x'.", new FileLocation(path, 2, 1))], errors);
    }

    private ConnectionConfiguration? Load() =>
        ConfigurationLoader.Load(directory.Path, errors);
}
