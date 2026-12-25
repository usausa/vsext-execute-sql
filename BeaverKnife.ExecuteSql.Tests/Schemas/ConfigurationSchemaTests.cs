namespace BeaverKnife.ExecuteSql.Schemas;

using System.Text.Json;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class ConfigurationSchemaTests : IDisposable
{
    private readonly JsonDocument schema = JsonDocument.Parse(SchemaValidator.Read(SchemaValidator.Configuration));

    public void Dispose()
    {
        schema.Dispose();
    }

    [Fact]
    public void KeysFollowConfigurationKeys()
    {
        Assert.Equal(
            [
                ConfigurationKeys.Schema,
                ConfigurationKeys.Connections,
                ConfigurationKeys.SelectedConnection,
                ConfigurationKeys.MaxRows,
                ConfigurationKeys.MaxCellLength,
                ConfigurationKeys.CommandTimeout
            ],
            GetKeys(schema.RootElement));
        Assert.Equal([ConfigurationKeys.Provider, ConfigurationKeys.ConnectionString, ConfigurationKeys.Confirm], GetKeys(GetConnection()));
    }

    [Fact]
    public void NamesFollowConfiguration()
    {
        var properties = GetConnection().GetProperty("properties");

        Assert.Equal(DatabaseProvider.All.Select(static x => x.Name), GetNames(properties.GetProperty(ConfigurationKeys.Provider)));
        Assert.Equal(ProtocolNames.ConfirmModes.Names, GetNames(properties.GetProperty(ConfigurationKeys.Confirm)));
    }

    [Fact]
    public void DefaultsFollowSettings()
    {
        var settings = new ExecutionSettings { Connections = [] };
        var connection = new ConnectionSettings { Name = string.Empty, Provider = DatabaseProvider.Sqlite, ConnectionString = string.Empty };

        Assert.Equal(settings.MaxRows, GetCount(ConfigurationKeys.MaxRows, "default"));
        Assert.Equal(settings.MaxCellLength, GetCount(ConfigurationKeys.MaxCellLength, "default"));
        Assert.Equal(settings.CommandTimeout, GetCount(ConfigurationKeys.CommandTimeout, "default"));
        Assert.Equal(ProtocolNames.ConfirmModes.GetName(connection.Confirm), GetConnection().GetProperty("properties").GetProperty(ConfigurationKeys.Confirm).GetProperty("default").GetString());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "$schema": "./execute-sql.schema.json", "connections": {} }""")]
    [InlineData("""{ "connections": { "a": { "provider": "sqlite", "connectionString": "Data Source=a.db" } } }""")]
    [InlineData("""{ "connections": { "a": { "provider": "sqlserver", "connectionString": "", "confirm": "changes" }, "日本": { "provider": "postgres", "connectionString": "" } }, "selectedConnection": "日本" }""")]
    [InlineData("""{ "connections": { "a": { "provider": "mysql", "connectionString": "", "confirm": "never" } }, "selectedConnection": "b" }""")]
    [InlineData("""{ "maxRows": 0, "maxCellLength": 0, "commandTimeout": 0 }""")]
    [InlineData("""{ "maxRows": 2147483647, "maxCellLength": 2147483647, "commandTimeout": 2147483647 }""")]
    public void ValidConfigurationIsAccepted(string json)
    {
        Assert.Empty(SchemaValidator.Validate(SchemaValidator.Configuration, json));
        Assert.Empty(Resolve(json));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("""{ "$schema": 1 }""")]
    [InlineData("""{ "unknown": 1 }""")]
    [InlineData("""{ "Connections": {} }""")]
    [InlineData("""{ "connections": [] }""")]
    [InlineData("""{ "connections": { "a": "Data Source=a.db" } }""")]
    [InlineData("""{ "connections": { "a": { "provider": "oracle", "connectionString": "" } } }""")]
    [InlineData("""{ "connections": { "a": { "provider": "SQLite", "connectionString": "" } } }""")]
    [InlineData("""{ "connections": { "a": { "provider": "sqlite", "connectionString": null } } }""")]
    [InlineData("""{ "connections": { "a": { "provider": "sqlite", "connectionString": "", "confirm": "always" } } }""")]
    [InlineData("""{ "connections": { "a": { "provider": "sqlite", "connectionString": "", "toolPath": "" } } }""")]
    [InlineData("""{ "selectedConnection": null }""")]
    [InlineData("""{ "maxRows": -1 }""")]
    [InlineData("""{ "maxRows": 2147483648 }""")]
    [InlineData("""{ "maxRows": "1" }""")]
    [InlineData("""{ "maxCellLength": -1 }""")]
    [InlineData("""{ "maxCellLength": 2147483648 }""")]
    [InlineData("""{ "maxCellLength": 1.5 }""")]
    [InlineData("""{ "commandTimeout": -1 }""")]
    [InlineData("""{ "commandTimeout": 2147483648 }""")]
    [InlineData("""{ "commandTimeout": null }""")]
    public void InvalidConfigurationIsRejected(string json)
    {
        Assert.NotEmpty(SchemaValidator.Validate(SchemaValidator.Configuration, json));
        Assert.NotEmpty(Resolve(json));
    }

    [Theory]
    [InlineData("""{ "connections": { "a": {} } }""")]
    [InlineData("""{ "connections": { "a": { "provider": "sqlite" } } }""")]
    [InlineData("""{ "connections": { "a": { "connectionString": "Data Source=a.db" } } }""")]
    public void PartOfConnectionIsAccepted(string json)
    {
        Assert.Empty(SchemaValidator.Validate(SchemaValidator.Configuration, json));
    }

    private static IReadOnlyList<ConfigurationError> Resolve(string json)
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, json);
        return ConfigurationResolver.Resolve(temp.Path).Errors;
    }

    private JsonElement GetConnection() =>
        schema.RootElement.GetProperty("properties").GetProperty(ConfigurationKeys.Connections).GetProperty("additionalProperties");

    private long GetCount(string key, string name) =>
        schema.RootElement.GetProperty("properties").GetProperty(key).GetProperty(name).GetInt64();

    private static IEnumerable<string> GetKeys(JsonElement element)
    {
        Assert.False(element.GetProperty("additionalProperties").GetBoolean());
        return element.GetProperty("properties").EnumerateObject().Select(static x => x.Name);
    }

    private static IEnumerable<string?> GetNames(JsonElement element) =>
        element.GetProperty("enum").EnumerateArray().Select(static x => x.GetString());
}
