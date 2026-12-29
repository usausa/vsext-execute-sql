namespace BeaverKnife.ExecuteSql.Core.Protocol;

using System.Text.Json;

public static class EventReader
{
    public static ExecutionEvent? Read(string line) => ProtocolJson.Read(line, new JsonDocumentOptions { MaxDepth = ProtocolJson.MaxDepth }, ReadEvent);

    private static ExecutionEvent? ReadEvent(JsonElement root)
    {
        return root.ReadString("event") switch
        {
            "confirm" => new ConfirmEvent(
                root.ReadInt32("id"),
                root.ReadName("reason", ProtocolNames.ConfirmReasons),
                root.ReadList("statements", static x => x.GetString()!),
                root.ReadString("dataSource"),
                root.FindString("database"))
            {
                Text = root.FindString("text")
            },
            "start" => new StartEvent(root.ReadInt32("id"), root.ReadInt32("protocol"), root.ReadString("tool"), root.ReadString("server")),
            "resultSet" => new ResultSetEvent(root.ReadInt32("index"), root.ReadList("columns", ReadColumn)),
            "rows" => new RowsEvent(root.ReadInt32("index"), root.ReadList("rows", ReadRow)) { Cut = root.FindList("cut", ReadCut) ?? [] },
            "resultSetEnd" => new ResultSetEndEvent(root.ReadInt32("index"), root.ReadInt64("rows"), root.FindInt64("total")),
            "affected" => new AffectedEvent(root.ReadInt64("rows"), root.FindString("statement")),
            "message" => new MessageEvent(ProtocolNames.MessageSeverities.Find(root.ReadString("severity")) ?? MessageSeverity.Info, root.ReadString("text")),
            "plan" => new PlanEvent(root.ReadName("mode", ProtocolNames.PlanModes), root.ReadString("format"), root.ReadString("raw"), PlanReader.ReadStatement(root.ReadObject("statement"))),
            "error" => new ErrorEvent(root.FindString("code"), root.ReadString("text"))
            {
                Line = root.FindInt32("line"),
                Column = root.FindInt32("column"),
                Protocol = root.FindInt32("protocol")
            },
            "end" => new EndEvent(root.ReadName("status", ProtocolNames.ExecutionStatuses), root.ReadDouble("elapsedMs")),
            _ => null
        };
    }

    private static ResultColumn ReadColumn(JsonElement element) =>
        new(element.ReadString("name"), element.ReadString("type"), ProtocolNames.ColumnKinds.Find(element.ReadString("kind")) ?? ColumnKind.Text, element.FindBoolean("nullable"));

    private static string?[] ReadRow(JsonElement element)
    {
        var cells = new string?[element.GetArrayLength()];
        var index = 0;
        foreach (var cell in element.EnumerateArray())
        {
            cells[index] = cell.GetString();
            index++;
        }

        return cells;
    }

    private static CutCell ReadCut(JsonElement element) =>
        new(element.ReadInt32("row"), element.ReadInt32("column"), element.ReadInt64("length"));
}
