namespace BeaverKnife.ExecuteSql.Core.Configuration;

using System.Text.Json;

internal sealed record ConfigurationEntry(string Path, int Line, string Name, string Key, JsonTokenType Kind, string Value, IReadOnlyList<ConfigurationEntry> Children)
{
    public ConfigurationError CreateError(string message) => new(Path, Line, message);
}
