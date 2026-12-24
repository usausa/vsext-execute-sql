namespace BeaverKnife.ExecuteSql.Core.Configuration;

using System.Text;
using System.Text.Json;
using System.Text.Unicode;

internal sealed class ConfigurationFileReader
{
    public const string InvalidJsonMessage = "The configuration file is not valid JSON.";

    public const string NotObjectMessage = "The configuration file must contain a JSON object.";

    private static readonly JsonReaderOptions ReaderOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly string path;

    private readonly List<ConfigurationError> errors;

    private ConfigurationFileReader(string path, List<ConfigurationError> errors)
    {
        this.path = path;
        this.errors = errors;
    }

    public static IReadOnlyList<ConfigurationEntry> Read(string path, List<ConfigurationError> errors)
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add(new ConfigurationError(path, null, ex.Message));
            return [];
        }

        var content = bytes.AsSpan();
        if (content.StartsWith(Encoding.UTF8.Preamble))
        {
            content = content[Encoding.UTF8.Preamble.Length..];
        }

        try
        {
            return new ConfigurationFileReader(path, errors).Parse(content);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            var line = ex is JsonException { LineNumber: { } number } ? (int)number + 1 : (int?)null;
            var message = Utf8.IsValid(content) ? InvalidJsonMessage : "The configuration file is not UTF-8.";
            errors.Add(new ConfigurationError(path, line, message));
            return [];
        }
    }

    private List<ConfigurationEntry> Parse(ReadOnlySpan<byte> content)
    {
        var reader = new Utf8JsonReader(content, ReaderOptions);
        if (!reader.Read() || (reader.TokenType != JsonTokenType.StartObject))
        {
            errors.Add(new ConfigurationError(path, 1, NotObjectMessage));
            return [];
        }

        var entries = ReadObject(ref reader, content, string.Empty);
        reader.Read();
        return entries;
    }

    private List<ConfigurationEntry> ReadObject(ref Utf8JsonReader reader, ReadOnlySpan<byte> content, string prefix)
    {
        var entries = new List<ConfigurationEntry>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        while (reader.Read() && (reader.TokenType == JsonTokenType.PropertyName))
        {
            var name = reader.GetString()!;
            var line = GetLine(content, reader.TokenStartIndex);
            reader.Read();
            var entry = ReadValue(ref reader, content, line, name, prefix + name);
            if (names.Add(name))
            {
                entries.Add(entry);
            }
            else
            {
                errors.Add(entry.CreateError($"Duplicate key '{entry.Key}'."));
            }
        }

        return entries;
    }

    private ConfigurationEntry ReadValue(ref Utf8JsonReader reader, ReadOnlySpan<byte> content, int line, string name, string key)
    {
        var kind = reader.TokenType;
        switch (kind)
        {
            case JsonTokenType.String:
                return new ConfigurationEntry(path, line, name, key, kind, reader.GetString()!, []);
            case JsonTokenType.StartObject:
                return new ConfigurationEntry(path, line, name, key, kind, string.Empty, ReadObject(ref reader, content, key + "."));
            default:
                var value = Encoding.UTF8.GetString(reader.ValueSpan);
                reader.Skip();
                return new ConfigurationEntry(path, line, name, key, kind, value, []);
        }
    }

    private static int GetLine(ReadOnlySpan<byte> content, long offset) =>
        content[..(int)offset].Count((byte)'\n') + 1;
}
