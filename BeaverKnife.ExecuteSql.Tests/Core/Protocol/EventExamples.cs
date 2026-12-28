namespace BeaverKnife.ExecuteSql.Core.Protocol;

internal static class EventExamples
{
    public static IReadOnlyList<(ExecutionEvent Event, string Line)> All { get; } =
    [
        (
            new ConfirmEvent(1, ConfirmReason.Changes, ["UPDATE", "DELETE"], "db01", "Sales"),
            """{"event":"confirm","id":1,"reason":"changes","statements":["UPDATE","DELETE"],"dataSource":"db01","database":"Sales"}"""),
        (
            new ConfirmEvent(2, ConfirmReason.WithoutWhere, ["DELETE"], "App/app.db", null),
            """{"event":"confirm","id":2,"reason":"withoutWhere","statements":["DELETE"],"dataSource":"App/app.db"}"""),
        (
            new StartEvent(1, 1, "1.0.0", "PostgreSQL 18.6"),
            """{"event":"start","id":1,"protocol":1,"tool":"1.0.0","server":"PostgreSQL 18.6"}"""),
        (
            new ResultSetEvent(0, [new ResultColumn("id", "integer", ColumnKind.Number, false), new ResultColumn("name", "text", ColumnKind.Text, null)]),
            """{"event":"resultSet","index":0,"columns":[{"name":"id","type":"integer","kind":"number","nullable":false},{"name":"name","type":"text","kind":"text"}]}"""),
        (
            new RowsEvent(0, [["1", "A"], ["2", null]]),
            """{"event":"rows","index":0,"rows":[["1","A"],["2",null]]}"""),
        (
            new RowsEvent(1, [["1", "AA"], ["2", "BB"]]) { Cut = [new CutCell(0, 1, 70000), new CutCell(1, 1, 3000000000)] },
            """{"event":"rows","index":1,"rows":[["1","AA"],["2","BB"]],"cut":[{"row":0,"column":1,"length":70000},{"row":1,"column":1,"length":3000000000}]}"""),
        (
            new ResultSetEndEvent(0, 2, 2),
            """{"event":"resultSetEnd","index":0,"rows":2,"total":2}"""),
        (
            new ResultSetEndEvent(1, 1000, null),
            """{"event":"resultSetEnd","index":1,"rows":1000}"""),
        (
            new AffectedEvent(3000000000, "UPDATE"),
            """{"event":"affected","rows":3000000000,"statement":"UPDATE"}"""),
        (
            new AffectedEvent(2, null),
            """{"event":"affected","rows":2}"""),
        (
            new MessageEvent(MessageSeverity.Info, "Done"),
            """{"event":"message","severity":"info","text":"Done"}"""),
        (
            new MessageEvent(MessageSeverity.Warning, "Value truncated"),
            """{"event":"message","severity":"warning","text":"Value truncated"}"""),
        (
            new ErrorEvent("42601", "syntax error") { Line = 3, Column = 8 },
            """{"event":"error","code":"42601","text":"syntax error","line":3,"column":8}"""),
        (
            new ErrorEvent(null, "Timeout"),
            """{"event":"error","text":"Timeout"}"""),
        (
            new ErrorEvent(ErrorEvent.ProtocolCode, "Protocol '2' is not supported.") { Protocol = 1 },
            """{"event":"error","code":"protocol","text":"Protocol '2' is not supported.","protocol":1}"""),
        (
            new EndEvent(ExecutionStatus.Ok, 123.4),
            """{"event":"end","status":"ok","elapsedMs":123.4}"""),
        (
            new EndEvent(ExecutionStatus.Error, 0),
            """{"event":"end","status":"error","elapsedMs":0}"""),
        (
            new EndEvent(ExecutionStatus.Canceled, 1),
            """{"event":"end","status":"canceled","elapsedMs":1}""")
    ];
}
