namespace BeaverKnife.ExecuteSql.Tools.Output;

using System.Buffers;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal sealed class DelimitedOutput : IExecutionOutput
{
    private const char Quote = '"';

    private readonly TextWriter writer;

    private readonly MessageWriter messages;

    private readonly char delimiter;

    private readonly SearchValues<char> specialCharacters;

    public DelimitedOutput(TextWriter writer, MessageWriter messages, char delimiter)
    {
        this.writer = writer;
        this.messages = messages;
        this.delimiter = delimiter;
        specialCharacters = SearchValues.Create([delimiter, Quote, '\r', '\n']);
    }

    public void Dispose()
    {
        writer.Dispose();
    }

    public void Write(ExecutionEvent value)
    {
        switch (value)
        {
            case ResultSetEvent resultSet:
                WriteNames(resultSet);
                break;
            case RowsEvent rows:
                foreach (var row in rows.Rows)
                {
                    WriteRow(row);
                }

                break;
            case ResultSetEndEvent:
                break;
            default:
                messages.Write(value);
                break;
        }

        writer.Flush();
    }

    private void WriteNames(ResultSetEvent resultSet)
    {
        if (resultSet.Index > 0)
        {
            writer.WriteLine();
        }

        WriteRow(resultSet.Columns.Select(static x => x.Name).ToArray());
    }

    private void WriteRow(string?[] values)
    {
        for (var i = 0; i < values.Length; i++)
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
