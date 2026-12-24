namespace BeaverKnife.ExecuteSql.Schemas;

using System.Text.Json;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class ConfigurationSchemaTests : IDisposable
{
    private readonly JsonDocument schema = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Schemas", "execute-sql.schema.json")));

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
    [InlineData(ConfigurationKeys.MaxRows)]
    [InlineData(ConfigurationKeys.MaxCellLength)]
    [InlineData(ConfigurationKeys.CommandTimeout)]
    public void RangesFollowResolver(string key)
    {
        var minimum = GetCount(key, "minimum");
        var maximum = GetCount(key, "maximum");

        Assert.True(IsValid(key, minimum));
        Assert.False(IsValid(key, minimum - 1));
        Assert.True(IsValid(key, maximum));
        Assert.False(IsValid(key, maximum + 1));
    }

    private static bool IsValid(string key, long value)
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, $$"""{ "{{key}}": {{value}} }""");
        return ConfigurationResolver.Resolve(temp.Path).Errors.Count == 0;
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
