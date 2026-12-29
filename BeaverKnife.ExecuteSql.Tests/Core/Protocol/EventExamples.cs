namespace BeaverKnife.ExecuteSql.Core.Protocol;

using BeaverKnife.ExecuteSql.Core.Plans;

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
            new ConfirmEvent(3, ConfirmReason.PlanRefused, [], "db01", "Sales") { Text = "denied" },
            """{"event":"confirm","id":3,"reason":"planRefused","statements":[],"dataSource":"db01","database":"Sales","text":"denied"}"""),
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
            new PlanEvent(PlanMode.Estimated, "sqlite-text", "QUERY PLAN\n", new PlanStatement("SELECT 1", "SELECT", new PlanOperator(0, PlanKind.Compute, "SELECT"))),
            """{"event":"plan","mode":"estimated","format":"sqlite-text","raw":"QUERY PLAN\n","statement":{"text":"SELECT 1","type":"SELECT","root":{"id":0,"kind":"compute","name":"SELECT"}}}"""),
        (
            new PlanEvent(PlanMode.Actual, "postgres-json", "[]", CreateStatement()),
            """{"event":"plan","mode":"actual","format":"postgres-json","raw":"[]","statement":{"text":"SELECT","type":"SELECT","cost":1.5,"elapsedMs":2.5,"cpuMs":3,"planningMs":0.25,"properties":{"a b":"1","c":""},"warnings":["w1"],"suggestions":[{"text":"s1","sql":"q"},{"text":"s2"}]""" +
            ""","root":{"id":1,"kind":"join","name":"Hash Join","detail":"Inner","role":"CTE s","object":{"schema":"public","table":"t","index":"ix","alias":"x"},"condition":"a = b","estimatedRows":10,"actualRows":5000000000,"loops":2,"cost":1.5,"selfCost":0.5,"elapsedMs":2.5,"selfMs":1.25,"cpuMs":3,"logicalReads":7,"physicalReads":0,"workers":4,"warnings":["w2"],"properties":{"p":"q"}""" +
            ""","children":[{"id":2,"kind":"tableScan","name":"Seq Scan","object":{"table":"t"}},{"id":3,"kind":"other","name":"New"}]}}}"""),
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

    private static PlanStatement CreateStatement() => new("SELECT", "SELECT", CreateRoot())
    {
        Cost = 1.5,
        ElapsedMs = 2.5,
        CpuMs = 3,
        PlanningMs = 0.25,
        Properties = [new PlanProperty("a b", "1"), new PlanProperty("c", string.Empty)],
        Warnings = ["w1"],
        Suggestions = [new PlanSuggestion("s1", "q"), new PlanSuggestion("s2", null)]
    };

    private static PlanOperator CreateRoot() => new(1, PlanKind.Join, "Hash Join")
    {
        Detail = "Inner",
        Role = "CTE s",
        Target = new PlanObject { Schema = "public", Table = "t", Index = "ix", Alias = "x" },
        Condition = "a = b",
        EstimatedRows = 10,
        ActualRows = 5000000000,
        Loops = 2,
        Cost = 1.5,
        SelfCost = 0.5,
        ElapsedMs = 2.5,
        SelfMs = 1.25,
        CpuMs = 3,
        LogicalReads = 7,
        PhysicalReads = 0,
        Workers = 4,
        Warnings = ["w2"],
        Properties = [new PlanProperty("p", "q")],
        Children = [new PlanOperator(2, PlanKind.TableScan, "Seq Scan") { Target = new PlanObject { Table = "t" } }, new PlanOperator(3, PlanKind.Other, "New")]
    };
}
