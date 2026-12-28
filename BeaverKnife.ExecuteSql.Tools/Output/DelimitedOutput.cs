namespace BeaverKnife.ExecuteSql.Tools.Output;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Core.Text;

internal sealed class DelimitedOutput : IExecutionOutput
{
    private readonly TextWriter writer;

    private readonly MessageWriter messages;

    private readonly DelimitedWriter rows;

    public DelimitedOutput(TextWriter writer, MessageWriter messages, char delimiter)
    {
        this.writer = writer;
        this.messages = messages;
        rows = new DelimitedWriter(writer, delimiter);
    }

    public bool CanRestart { get; private set; } = true;

    public void Dispose()
    {
        writer.Dispose();
    }

    public void Write(ExecutionEvent value)
    {
        switch (value)
        {
            case ResultSetEvent resultSet:
                CanRestart = false;
                WriteNames(resultSet);
                break;
            case RowsEvent x:
                foreach (var row in x.Rows)
                {
                    rows.WriteRow(row);
                }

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

        rows.WriteRow(resultSet.Columns.Select(static x => x.Name).ToArray());
    }
}
