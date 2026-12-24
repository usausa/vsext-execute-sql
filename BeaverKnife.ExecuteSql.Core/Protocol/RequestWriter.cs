namespace BeaverKnife.ExecuteSql.Core.Protocol;

using System.Buffers;
using System.Text;
using System.Text.Json;

public static class RequestWriter
{
    public static string WriteRequest(ExecuteRequest request) => Write(json =>
    {
        json.WriteNumber("protocol", ProtocolVersion.Current);
        json.WriteNumber("id", request.Id);
        json.WriteString("connectionString", request.ConnectionString);
        json.WriteString("baseDirectory", request.BaseDirectory);
        json.WriteString("sql", request.Sql);
        json.WriteNumber("maxRows", request.MaxRows);
        json.WriteNumber("maxCellLength", request.MaxCellLength);
        json.WriteNumber("commandTimeout", request.CommandTimeout);
        json.WriteString("plan", ProtocolNames.PlanModes.GetName(request.Plan));
        json.WriteString("confirm", ProtocolNames.ConfirmModes.GetName(request.Confirm));
        json.WriteBoolean("continueOnError", request.ContinueOnError);
    });

    public static string WriteAnswer(ConfirmAnswer answer) => Write(json =>
    {
        json.WriteNumber("id", answer.Id);
        json.WriteBoolean("confirm", answer.Confirm);
    });

    private static string Write(Action<Utf8JsonWriter> write)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(buffer, ProtocolJson.WriterOptions))
        {
            json.WriteStartObject();
            write(json);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }
}
