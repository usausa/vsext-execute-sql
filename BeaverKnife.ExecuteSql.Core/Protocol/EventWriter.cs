namespace BeaverKnife.ExecuteSql.Core.Protocol;

using System.Buffers;
using System.Text.Json;

public static class EventWriter
{
    public static void Write(IBufferWriter<byte> output, ExecutionEvent value)
    {
        using (var json = new Utf8JsonWriter(output, ProtocolJson.WriterOptions))
        {
            json.WriteStartObject();
            WriteContent(json, value);
            json.WriteEndObject();
        }

        output.Write("\n"u8);
    }

    private static void WriteContent(Utf8JsonWriter json, ExecutionEvent value)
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
                WriteResultSet(json, resultSet);
                break;
            case RowsEvent rows:
                WriteRows(json, rows);
                break;
            case ResultSetEndEvent resultSetEnd:
                json.WriteString("event", "resultSetEnd");
                json.WriteNumber("index", resultSetEnd.Index);
                json.WriteNumber("rows", resultSetEnd.Rows);
                WriteOptionalNumber(json, "total", resultSetEnd.Total);
                break;
            case AffectedEvent affected:
                json.WriteString("event", "affected");
                json.WriteNumber("rows", affected.Rows);
                json.WriteString("statement", affected.Statement);
                break;
            case MessageEvent message:
                json.WriteString("event", "message");
                json.WriteString("severity", ProtocolNames.MessageSeverities.GetName(message.Severity));
                json.WriteString("text", message.Text);
                break;
            case ErrorEvent error:
                json.WriteString("event", "error");
                WriteOptionalString(json, "code", error.Code);
                json.WriteString("text", error.Text);
                WriteOptionalNumber(json, "line", error.Line);
                WriteOptionalNumber(json, "column", error.Column);
                WriteOptionalNumber(json, "protocol", error.Protocol);
                break;
            case EndEvent end:
                json.WriteString("event", "end");
                json.WriteString("status", ProtocolNames.ExecutionStatuses.GetName(end.Status));
                json.WriteNumber("elapsedMs", end.ElapsedMs);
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
        WriteOptionalString(json, "database", confirm.Database);
    }

    private static void WriteResultSet(Utf8JsonWriter json, ResultSetEvent resultSet)
    {
        json.WriteString("event", "resultSet");
        json.WriteNumber("index", resultSet.Index);
        json.WriteStartArray("columns");
        foreach (var column in resultSet.Columns)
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

    private static void WriteRows(Utf8JsonWriter json, RowsEvent rows)
    {
        json.WriteString("event", "rows");
        json.WriteNumber("index", rows.Index);
        json.WriteStartArray("rows");
        foreach (var row in rows.Rows)
        {
            json.WriteStartArray();
            foreach (var cell in row)
            {
                json.WriteStringValue(cell);
            }

            json.WriteEndArray();
        }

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

    private static void WriteOptionalString(Utf8JsonWriter json, string key, string? value)
    {
        if (value is not null)
        {
            json.WriteString(key, value);
        }
    }

    private static void WriteOptionalNumber(Utf8JsonWriter json, string key, long? value)
    {
        if (value is { } number)
        {
            json.WriteNumber(key, number);
        }
    }
}
