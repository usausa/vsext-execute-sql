namespace BeaverKnife.ExecuteSql.Core.Configuration;

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

public static class SelectionWriter
{
    private const string DefaultIndent = "  ";

    private static readonly JsonReaderOptions ReaderOptions = new()
    {
        CommentHandling = JsonCommentHandling.Allow,
        AllowTrailingCommas = true
    };

    public static ConfigurationError? Write(string directory, string connectionName)
    {
        var path = Path.Combine(directory, ConfigurationKeys.UserFileName);
        try
        {
            using var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
            var original = new byte[stream.Length];
            stream.ReadExactly(original);
            if (SetSelection(original, connectionName) is not { } content)
            {
                return new ConfigurationError(path, 1, ConfigurationFileReader.NotObjectMessage);
            }

            if (!content.AsSpan().SequenceEqual(original))
            {
                stream.Position = 0;
                stream.Write(content);
                stream.SetLength(content.Length);
            }

            return null;
        }
        catch (JsonException ex)
        {
            return new ConfigurationError(path, (int?)ex.LineNumber + 1, ConfigurationFileReader.InvalidJsonMessage);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new ConfigurationError(path, null, ex.Message);
        }
    }

    internal static byte[]? SetSelection(ReadOnlySpan<byte> content, string connectionName)
    {
        if (content.IsEmpty)
        {
            content = Encoding.UTF8.GetBytes("{}" + Environment.NewLine);
        }

        var preamble = content.StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble : [];
        var value = $"\"{JsonEncodedText.Encode(connectionName, JavaScriptEncoder.UnsafeRelaxedJsonEscaping)}\"";
        return SetValue(content[preamble.Length..], value) is { } result ? [.. preamble, .. result] : null;
    }

    private static byte[]? SetValue(ReadOnlySpan<byte> content, string value)
    {
        var reader = new Utf8JsonReader(content, ReaderOptions);
        ReadToken(ref reader);
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            return null;
        }

        var lastStart = -1;
        var lastEnd = -1;
        var hasTrailingComma = false;
        while (true)
        {
            var end = (int)reader.BytesConsumed;
            reader.Read();
            var start = (int)reader.TokenStartIndex;
            hasTrailingComma |= content[end..start].Contains((byte)',');
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                break;
            }

            if (reader.TokenType == JsonTokenType.Comment)
            {
                continue;
            }

            lastStart = start;
            var isSelection = reader.ValueTextEquals(ConfigurationKeys.SelectedConnection);
            ReadToken(ref reader);
            var valueStart = (int)reader.TokenStartIndex;
            reader.Skip();
            lastEnd = (int)reader.BytesConsumed;
            hasTrailingComma = false;
            if (isSelection)
            {
                return [.. content[..valueStart], .. Encoding.UTF8.GetBytes(value), .. content[lastEnd..]];
            }
        }

        var close = (int)reader.TokenStartIndex;
        var insertion = content[..close].TrimEnd(" \t\r\n"u8).Length;
        var newLine = GetNewLine(content);
        var item = $"\"{ConfigurationKeys.SelectedConnection}\": {value}";
        if (lastStart < 0)
        {
            return [.. content[..insertion], .. Encoding.UTF8.GetBytes(newLine + DefaultIndent + item + newLine), .. content[close..]];
        }

        var separator = content[lastEnd..close].Contains((byte)'\n') ? newLine + GetIndent(content[..lastStart]) : " ";
        return
        [
            .. content[..lastEnd],
            .. hasTrailingComma ? ""u8 : ","u8,
            .. content[lastEnd..insertion],
            .. Encoding.UTF8.GetBytes(separator + item + (hasTrailingComma ? "," : string.Empty)),
            .. content[insertion..]
        ];
    }

    private static void ReadToken(ref Utf8JsonReader reader)
    {
        while (reader.Read() && (reader.TokenType == JsonTokenType.Comment))
        {
        }
    }

    private static string GetNewLine(ReadOnlySpan<byte> content)
    {
        var index = content.IndexOf((byte)'\n');
        if (index < 0)
        {
            return Environment.NewLine;
        }

        return content[..index].EndsWith("\r"u8) ? "\r\n" : "\n";
    }

    private static string GetIndent(ReadOnlySpan<byte> before)
    {
        var line = before[(before.LastIndexOf((byte)'\n') + 1)..];
        return line.IndexOfAnyExcept((byte)' ', (byte)'\t') < 0 ? Encoding.UTF8.GetString(line) : DefaultIndent;
    }
}
