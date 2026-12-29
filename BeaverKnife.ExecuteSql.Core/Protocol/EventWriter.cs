namespace BeaverKnife.ExecuteSql.Core.Protocol;

using System.Buffers;
using System.Text.Json;

public static class EventWriter
{
    public static Utf8JsonWriter CreateWriter(Stream stream) => new(stream, ProtocolJson.WriterOptions);

    public static void Write(IBufferWriter<byte> output, ExecutionEvent value)
    {
        using (var json = new Utf8JsonWriter(output, ProtocolJson.WriterOptions))
        {
            json.WriteStartObject();
            WriteEvent(json, value);
            json.WriteEndObject();
        }

        output.Write("\n"u8);
    }

    public static void WriteColumns(Utf8JsonWriter json, IReadOnlyList<ResultColumn> columns)
    {
        json.WriteStartArray("columns");
        foreach (var column in columns)
        {
            json.WriteStartObject();
            json.WriteString("name", column.Name);
            json.WriteString("type", column.Type);
            json.WriteString("kind", ProtocolNames.ColumnKinds.GetName(column.Kind));
            if (column.Nullable is { } nullable)
            {
                json.WriteBoolean("nullable", nullable);
            }

            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    public static void WriteRows(Utf8JsonWriter json, IReadOnlyList<string?[]> rows)
    {
        foreach (var row in rows)
        {
            json.WriteStartArray();
            foreach (var cell in row)
            {
                json.WriteStringValue(cell);
            }

            json.WriteEndArray();
        }
    }

    public static void WriteContent(Utf8JsonWriter json, AffectedEvent affected)
    {
        json.WriteNumber("rows", affected.Rows);
        json.WriteOptionalString("statement", affected.Statement);
    }

    public static void WriteContent(Utf8JsonWriter json, MessageEvent message)
    {
        json.WriteString("severity", ProtocolNames.MessageSeverities.GetName(message.Severity));
        json.WriteString("text", message.Text);
    }

    public static void WriteContent(Utf8JsonWriter json, PlanEvent plan)
    {
        json.WriteString("mode", ProtocolNames.PlanModes.GetName(plan.Mode));
        json.WriteString("format", plan.Format);
        json.WriteString("raw", plan.Raw);
        json.WriteStartObject("statement");
        PlanWriter.WriteContent(json, plan.Statement);
        json.WriteEndObject();
    }

    public static void WriteContent(Utf8JsonWriter json, ErrorEvent error)
    {
        json.WriteOptionalString("code", error.Code);
        json.WriteString("text", error.Text);
        json.WriteOptionalNumber("line", error.Line);
        json.WriteOptionalNumber("column", error.Column);
        json.WriteOptionalNumber("protocol", error.Protocol);
    }

    public static void WriteContent(Utf8JsonWriter json, EndEvent end)
    {
        json.WriteString("status", ProtocolNames.ExecutionStatuses.GetName(end.Status));
        json.WriteNumber("elapsedMs", end.ElapsedMs);
    }

    private static void WriteEvent(Utf8JsonWriter json, ExecutionEvent value)
    {
        switch (value)
        {
            case ConfirmEvent confirm:
                WriteConfirm(json, confirm);
                break;
            case StartEvent start:
                json.WriteString("event", "start");
                json.WriteNumber("id", start.Id);
                json.WriteNumber("protocol", start.Protocol);
                json.WriteString("tool", start.Tool);
                json.WriteString("server", start.Server);
                break;
            case ResultSetEvent resultSet:
                json.WriteString("event", "resultSet");
                json.WriteNumber("index", resultSet.Index);
                WriteColumns(json, resultSet.Columns);
                break;
            case RowsEvent rows:
                WriteRows(json, rows);
                break;
            case ResultSetEndEvent resultSetEnd:
                json.WriteString("event", "resultSetEnd");
                json.WriteNumber("index", resultSetEnd.Index);
                json.WriteNumber("rows", resultSetEnd.Rows);
                json.WriteOptionalNumber("total", resultSetEnd.Total);
                break;
            case AffectedEvent affected:
                json.WriteString("event", "affected");
                WriteContent(json, affected);
                break;
            case MessageEvent message:
                json.WriteString("event", "message");
                WriteContent(json, message);
                break;
            case PlanEvent plan:
                json.WriteString("event", "plan");
                WriteContent(json, plan);
                break;
            case ErrorEvent error:
                json.WriteString("event", "error");
                WriteContent(json, error);
                break;
            case EndEvent end:
                json.WriteString("event", "end");
                WriteContent(json, end);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(value));
        }
    }

    private static void WriteConfirm(Utf8JsonWriter json, ConfirmEvent confirm)
    {
        json.WriteString("event", "confirm");
        json.WriteNumber("id", confirm.Id);
        json.WriteString("reason", ProtocolNames.ConfirmReasons.GetName(confirm.Reason));
        json.WriteStartArray("statements");
        foreach (var statement in confirm.Statements)
        {
            json.WriteStringValue(statement);
        }

        json.WriteEndArray();
        json.WriteString("dataSource", confirm.DataSource);
        json.WriteOptionalString("database", confirm.Database);
        json.WriteOptionalString("text", confirm.Text);
    }

    private static void WriteRows(Utf8JsonWriter json, RowsEvent rows)
    {
        json.WriteString("event", "rows");
        json.WriteNumber("index", rows.Index);
        json.WriteStartArray("rows");
        WriteRows(json, rows.Rows);
        json.WriteEndArray();
        if (rows.Cut.Count == 0)
        {
            return;
        }

        json.WriteStartArray("cut");
        foreach (var cut in rows.Cut)
        {
            json.WriteStartObject();
            json.WriteNumber("row", cut.Row);
            json.WriteNumber("column", cut.Column);
            json.WriteNumber("length", cut.Length);
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }
}
