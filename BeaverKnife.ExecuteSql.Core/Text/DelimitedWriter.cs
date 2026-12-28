namespace BeaverKnife.ExecuteSql.Core.Text;

using System.Buffers;

public sealed class DelimitedWriter
{
    private const char Quote = '"';

    private readonly TextWriter writer;

    private readonly char delimiter;

    private readonly SearchValues<char> specialCharacters;

    public DelimitedWriter(TextWriter writer, char delimiter)
    {
        this.writer = writer;
        this.delimiter = delimiter;
        specialCharacters = SearchValues.Create(delimiter, Quote, '\r', '\n');
    }

    public void WriteRow(IReadOnlyList<string?> values)
    {
        for (var i = 0; i < values.Count; i++)
        {
            if (i > 0)
            {
                writer.Write(delimiter);
            }

            WriteValue(values[i]);
        }

        writer.WriteLine();
    }

    private void WriteValue(string? value)
    {
        if ((value is null) || ((value.Length > 0) && !value.AsSpan().ContainsAny(specialCharacters)))
        {
            writer.Write(value);
            return;
        }

        writer.Write(Quote);
        writer.Write(value.Replace("\"", "\"\"", StringComparison.Ordinal));
        writer.Write(Quote);
    }
}
