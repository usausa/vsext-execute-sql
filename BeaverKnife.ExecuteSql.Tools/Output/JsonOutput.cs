namespace BeaverKnife.ExecuteSql.Tools.Output;

using System.Text.Json;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal sealed class JsonOutput : IExecutionOutput
{
    private readonly List<AffectedEvent> affected = [];

    private readonly List<MessageEvent> messages = [];

    private readonly List<PlanEvent> plans = [];

    private readonly List<ErrorEvent> errors = [];

    private readonly Stream stream;

    private readonly Utf8JsonWriter json;

    private bool isStarted;

    public JsonOutput(Stream stream)
    {
        this.stream = stream;
        json = EventWriter.CreateWriter(stream);
        json.WriteStartObject();
    }

    public bool CanRestart { get; private set; } = true;

    public void Dispose()
    {
        json.Dispose();
        stream.Dispose();
    }

    public void Write(ExecutionEvent value)
    {
        switch (value)
        {
            case StartEvent when isStarted:
                affected.Clear();
                messages.Clear();
                plans.Clear();
                errors.Clear();
                break;
            case StartEvent start:
                json.WriteString("server", start.Server);
                json.WriteStartArray("results");
                isStarted = true;
                break;
            case ResultSetEvent resultSet:
                CanRestart = false;
                json.WriteStartObject();
                EventWriter.WriteColumns(json, resultSet.Columns);
                json.WriteStartArray("rows");
                break;
            case RowsEvent rows:
                EventWriter.WriteRows(json, rows.Rows);
                json.Flush();
                break;
            case ResultSetEndEvent resultSetEnd:
                WriteResultSetEnd(resultSetEnd);
                break;
            case AffectedEvent x:
                affected.Add(x);
                break;
            case MessageEvent x:
                messages.Add(x);
                break;
            case PlanEvent x:
                plans.Add(x);
                break;
            case ErrorEvent x:
                errors.Add(x);
                break;
            case EndEvent end:
                WriteEnd(end);
                break;
        }
    }

    private void WriteResultSetEnd(ResultSetEndEvent resultSetEnd)
    {
        json.WriteEndArray();
        if (resultSetEnd.Total is { } total)
        {
            json.WriteNumber("total", total);
        }

        json.WriteEndObject();
    }

    private void WriteEnd(EndEvent end)
    {
        if (!isStarted)
        {
            json.WriteStartArray("results");
        }

        json.WriteEndArray();
        WriteList("affected", affected, EventWriter.WriteContent);
        WriteList("messages", messages, EventWriter.WriteContent);
        WriteList("plans", plans, EventWriter.WriteContent);
        WriteList("errors", errors, EventWriter.WriteContent);
        EventWriter.WriteContent(json, end);
        json.WriteEndObject();
        json.Flush();
        stream.Write("\n"u8);
    }

    private void WriteList<T>(string name, List<T> values, Action<Utf8JsonWriter, T> writeContent)
    {
        json.WriteStartArray(name);
        foreach (var value in values)
        {
            json.WriteStartObject();
            writeContent(json, value);
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }
}
