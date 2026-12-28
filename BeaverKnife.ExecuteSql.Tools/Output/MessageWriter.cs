namespace BeaverKnife.ExecuteSql.Tools.Output;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal sealed class MessageWriter
{
    private readonly TextWriter writer;

    private readonly string sourceName;

    public MessageWriter(TextWriter writer, string sourceName)
    {
        this.writer = writer;
        this.sourceName = sourceName;
    }

    public void Write(ExecutionEvent value)
    {
        switch (value)
        {
            case ResultSetEndEvent resultSetEnd when resultSetEnd.Total != resultSetEnd.Rows:
                writer.WriteLine(RowCountText.Format(resultSetEnd));
                break;
            case AffectedEvent affected:
                writer.WriteLine(affected.Rows == 1 ? "(1 row affected)" : $"({affected.Rows} rows affected)");
                break;
            case MessageEvent message:
                writer.WriteLine(message.Severity == MessageSeverity.Warning ? $"warning: {message.Text}" : message.Text);
                break;
            case ErrorEvent error:
                writer.WriteLine($"{FormatLocation(error)}error{(error.Code is null ? string.Empty : $" {error.Code}")}: {error.Text}");
                break;
            case EndEvent { Status: ExecutionStatus.Canceled }:
                writer.WriteLine("Canceled.");
                break;
        }

        writer.Flush();
    }

    private string FormatLocation(ErrorEvent error) =>
        error.Line is null ? string.Empty : $"{sourceName}({error.Line}{(error.Column is null ? string.Empty : $",{error.Column}")}): ";
}
