namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using System.Text.Json;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class PostgresPlanReaderTests
{
    [Fact]
    public void StatementIsRead()
    {
        var text = $$$"""
            [{"Plan": {{{CreateNode("Result", "'Total Cost': 1.5")}}},
              "Settings": {"work_mem": "64kB", "enable_seqscan": "off"},
              "Planning Time": 0.25,
              "Triggers": [{"Trigger Name": "a", "Relation": "t", "Time": 1.5, "Calls": 2}, {"Trigger Name": "b", "Constraint Name": "fk", "Relation": "u", "Time": 3, "Calls": 4}],
              "JIT": {"Functions": 5, "Options": {"Inlining": false}, "Timing": {"Generation": {"Total": 1}, "Total": 12.5}},
              "Execution Time": 20.5}]
            """;

        var plan = Assert.Single(PostgresPlanReader.Read(PostgresStatementReader.Read("-- a\nWITH a AS (SELECT 1)\nUPDATE t SET a = 1 ;")[0], PlanMode.Actual, text));

        Assert.Equal((PlanMode.Actual, "postgres-json", text), (plan.Mode, plan.Format, plan.Raw));
        var statement = plan.Statement;
        Assert.Equal(("WITH a AS (SELECT 1)\nUPDATE t SET a = 1", "UPDATE"), (statement.Text, statement.Type));
        Assert.Equal((1.5, 20.5, 0.25), (statement.Cost, statement.ElapsedMs, statement.PlanningMs));
        Assert.Equal(
            [new PlanProperty("work_mem", "64kB"), new PlanProperty("enable_seqscan", "off"), new PlanProperty("JIT", "12.5 ms (functions: 5)"), new PlanProperty("Trigger 'a' on 't'", "1.5 ms (calls: 2)"), new PlanProperty("Trigger 'fk' on 'u'", "3 ms (calls: 4)")],
            statement.Properties);
    }

    [Fact]
    public void ValuesThatAreNotMeasuredAreMissing()
    {
        var plan = Assert.Single(Read($$$"""[{"Plan": {{{CreateNode("Seq Scan", "'Plan Rows': 10, 'Total Cost': 2")}}}, "JIT": {"Functions": 5}}]"""));

        Assert.Empty(plan.Statement.Properties);
        Assert.Null(plan.Statement.ElapsedMs);
        var root = plan.Statement.Root;
        Assert.Equal((10, 2, 2), (root.EstimatedRows, root.Cost, root.SelfCost));
        Assert.Equal((null, null, null, null), (root.ActualRows, root.Loops, root.ElapsedMs, root.SelfMs));
        Assert.Equal((null, null, null), (root.LogicalReads, root.PhysicalReads, root.Workers));
    }

    [Fact]
    public void QueriesAreSeparated()
    {
        var plans = Read($$$"""["Utility Statement", {"Plan": {{{CreateNode("Seq Scan")}}}}, {"Plan": {{{CreateNode("Result")}}}}]""");

        Assert.Equal(["Seq Scan", "Result"], plans.Select(static x => x.Statement.Root.Name));
        Assert.All(plans, static x => Assert.Equal(x.Statement.Root.Name, Assert.Single(Read(x.Raw)).Statement.Root.Name));
        Assert.Empty(Read("[]"));
        Assert.Empty(Read("""["CREATE TABLE AS"]"""));
    }

    [Fact]
    public void OperatorIsRead()
    {
        var root = ReadRoot(CreateNode(
            "Nested Loop",
            "'Join Type': 'Left', 'Total Cost': 10, 'Plan Rows': 5, 'Actual Total Time': 9.5, 'Actual Rows': 6, 'Actual Loops': 1, 'Shared Hit Blocks': 20, 'Shared Read Blocks': 3, 'Local Hit Blocks': 4, 'Local Read Blocks': 5",
            CreateNode("Seq Scan", "'Relation Name': 't', 'Schema': 's', 'Alias': 'x', 'Total Cost': 4, 'Plan Rows': 3, 'Actual Total Time': 2, 'Actual Rows': 3, 'Actual Loops': 1, 'Shared Hit Blocks': 10, 'Shared Read Blocks': 1"),
            CreateNode("Index Scan", "'Relation Name': 'u', 'Index Name': 'i', 'Total Cost': 8, 'Plan Rows': 2, 'Actual Total Time': 1.5, 'Actual Rows': 0.67, 'Actual Loops': 3, 'Shared Hit Blocks': 5, 'Local Read Blocks': 5")));

        Assert.Equal([0, 1, 2], root.Enumerate().Select(static x => x.Id));
        Assert.Equal((PlanKind.Join, "Nested Loop", "Left Join", null), (root.Kind, root.Name, root.Detail, root.Target));
        Assert.Equal((5, 6, 1), (root.EstimatedRows, root.ActualRows, root.Loops));
        Assert.Equal((10, 0), (root.Cost, root.SelfCost));
        Assert.Equal((9.5, 3, 11, 2), (root.ElapsedMs, root.SelfMs, root.LogicalReads, root.PhysicalReads));
        var scan = root.Children[0];
        Assert.Equal(new PlanObject { Schema = "s", Table = "t", Alias = "x" }, scan.Target);
        Assert.Contains(new PlanProperty("Alias", "x"), scan.Properties);
        Assert.DoesNotContain(root.Properties, static x => x.Name == "Plans");
        var index = root.Children[1];
        Assert.Equal(new PlanObject { Table = "u", Index = "i" }, index.Target);
        Assert.Equal((6, 2, 3, 4.5, 4.5), (index.EstimatedRows, index.ActualRows, index.Loops, index.ElapsedMs, index.SelfMs));
        Assert.Equal((10, 5), (index.LogicalReads, index.PhysicalReads));
    }

    [Fact]
    public void OperatorWithoutExecutionHasNoTime()
    {
        var root = ReadRoot(CreateNode("Seq Scan", "'Plan Rows': 7, 'Actual Total Time': 0, 'Actual Rows': 0, 'Actual Loops': 0"));

        Assert.Equal((7, 0, 0, 0, 0), (root.EstimatedRows, root.ActualRows, root.Loops, root.ElapsedMs, root.SelfMs));
    }

    [Theory]
    [InlineData("Gather", 1, 3, 1)]
    [InlineData("Gather", 1, 2, 1.5)]
    [InlineData("Gather Merge", 2, 6, 1)]
    public void TimeOfParallelOperatorIsDividedByProcesses(string name, int loops, int processLoops, double expected)
    {
        var root = ReadRoot(CreateNode(
            name,
            $"'Workers Planned': 2, 'Workers Launched': 2, 'Actual Total Time': 50, 'Actual Rows': 1, 'Actual Loops': {loops}",
            CreateNode("Nested Loop", $"'Parallel Aware': true, 'Actual Total Time': 15, 'Actual Rows': 1, 'Actual Loops': {processLoops}", CreateNode("Index Scan", "'Actual Total Time': 0.01, 'Actual Rows': 1, 'Actual Loops': 300")),
            CreateNode("Result", "'Parent Relationship': 'InitPlan', 'Subplan Name': 'InitPlan 1', 'Actual Total Time': 2, 'Actual Rows': 1, 'Actual Loops': 1")));

        Assert.Equal(2, root.Workers);
        Assert.Equal((15 * loops, 2), (root.Children[0].ElapsedMs, root.Children[1].ElapsedMs));
        Assert.Equal((expected, 300), (root.Children[0].Children[0].ElapsedMs, root.Children[0].Children[0].ActualRows));
    }

    [Theory]
    [InlineData("InitPlan 1", "(a = (InitPlan 1).col1)")]
    [InlineData("InitPlan 1 (returns $0)", "(a = $0)")]
    [InlineData("InitPlan 12 (returns $1,$2)", "(a = $2)")]
    public void TimeOfInitPlanIsSubtractedFromUser(string name, string filter)
    {
        var root = ReadRoot(CreateNode(
            "Limit",
            "'Output': ['x', '(InitPlan 1).col1', '$0', '$2', '$10'], 'Actual Total Time': 21, 'Actual Loops': 1",
            CreateNode("Result", $"'Parent Relationship': 'InitPlan', 'Subplan Name': '{name}', 'Actual Total Time': 8, 'Actual Loops': 1, 'Shared Hit Blocks': 3"),
            CreateNode("Sort", "'Filter': '(b = $20) AND (InitPlan 11).col1', 'Actual Total Time': 20, 'Actual Loops': 1, 'Shared Hit Blocks': 5", CreateNode("Seq Scan", $"'Filter': '{filter}', 'Actual Total Time': 10, 'Actual Loops': 1, 'Shared Hit Blocks': 5"))));

        Assert.Equal([1, 8, 10, 2], root.Enumerate().Select(static x => x.SelfMs));
        Assert.Equal([0, 3, 0, 2], root.Enumerate().Select(static x => x.LogicalReads));
        Assert.Equal(name, root.Children[0].Role);
    }

    [Theory]
    [InlineData(5, 0)]
    [InlineData(0, 0)]
    [InlineData(10, 2)]
    public void TimeOfInitPlanIsNotSubtractedFromItself(int time, double expected)
    {
        var root = ReadRoot(CreateNode(
            "Limit",
            "'Actual Total Time': 21, 'Actual Loops': 1",
            CreateNode("Result", "'Parent Relationship': 'InitPlan', 'Subplan Name': 'InitPlan 1 (returns $0)', 'Actual Total Time': 8, 'Actual Loops': 1"),
            CreateNode("Seq Scan", $"'Filter': '(a = $0)', 'Actual Total Time': {time}, 'Actual Loops': 1")));

        Assert.Equal([21 - time, 8, expected], root.Enumerate().Select(static x => x.SelfMs));
        Assert.All(root.Enumerate(), static x => Assert.Equal(0, x.LogicalReads));
    }

    [Fact]
    public void TimeOfInitPlanIsSubtractedFromLongestUser()
    {
        var root = ReadRoot(CreateNode(
            "Append",
            "'Actual Total Time': 60, 'Actual Loops': 1",
            CreateNode("Result", "'Parent Relationship': 'InitPlan', 'Subplan Name': 'InitPlan 1', 'Actual Total Time': 8, 'Actual Loops': 1"),
            CreateNode("Gather", "'Actual Total Time': 20, 'Actual Loops': 1", CreateNode("Seq Scan", "'Actual Total Time': 1, 'Actual Loops': 3")),
            CreateNode("Seq Scan", "'Filter': '(a = (InitPlan 1).col1)', 'Actual Total Time': 12, 'Actual Loops': 1"),
            CreateNode("Seq Scan", "'Filter': '(b = (InitPlan 1).col1)', 'Actual Total Time': 9, 'Actual Loops': 1")));

        Assert.Equal([19, 8, 19, 1, 4, 9], root.Enumerate().Select(static x => x.SelfMs));
    }

    [Theory]
    [InlineData("Gather")]
    [InlineData("Gather Merge")]
    public void TimeOfInitPlanIsSubtractedFromGather(string name)
    {
        var plan = CreateNode("Result", "'Parent Relationship': 'InitPlan', 'Subplan Name': 'InitPlan 1', 'Actual Total Time': 30, 'Actual Loops': 1");
        var scan = CreateNode("Seq Scan", "'Filter': '(a = (InitPlan 1).col1)', 'Actual Total Time': 15, 'Actual Loops': 3");

        Assert.Equal([2, 30, 3, 15], ReadRoot(CreateNode("Aggregate", "'Actual Total Time': 50, 'Actual Loops': 1", plan, CreateNode(name, "'Actual Total Time': 48, 'Actual Loops': 1", scan))).Enumerate().Select(static x => x.SelfMs));
        Assert.Equal([3, 30, 15], ReadRoot(CreateNode(name, "'Actual Total Time': 48, 'Actual Loops': 1", plan, scan)).Enumerate().Select(static x => x.SelfMs));
    }

    [Fact]
    public void TimeOfInitPlanInGatherIsSubtractedFromUser()
    {
        var root = ReadRoot(CreateNode(
            "Gather",
            "'Actual Total Time': 20, 'Actual Loops': 1",
            CreateNode(
                "Limit",
                "'Actual Total Time': 15, 'Actual Loops': 3",
                CreateNode("Result", "'Parent Relationship': 'InitPlan', 'Subplan Name': 'InitPlan 1', 'Actual Total Time': 6, 'Actual Loops': 3"),
                CreateNode("Seq Scan", "'Filter': '(a = (InitPlan 1).col1)', 'Actual Total Time': 14, 'Actual Loops': 3"))));

        Assert.Equal([5, 1, 6, 8], root.Enumerate().Select(static x => x.SelfMs));
    }

    [Fact]
    public void TimeOfInitPlanWithoutUserIsSubtractedFromParent()
    {
        var root = ReadRoot(CreateNode("Limit", "'Actual Total Time': 21, 'Actual Loops': 1", CreateNode("Result", "'Parent Relationship': 'InitPlan', 'Subplan Name': 'InitPlan 1', 'Actual Total Time': 8, 'Actual Loops': 1")));

        Assert.Equal([13, 8], root.Enumerate().Select(static x => x.SelfMs));
    }

    [Fact]
    public void TimeOfCteIsSubtractedFromScans()
    {
        const string usage = "'Actual Loops': 1, 'Actual Total Time'";
        var root = ReadRoot(CreateNode(
            "Hash Join",
            $"{usage}: 50",
            CreateNode("Recursive Union", $"'Parent Relationship': 'InitPlan', 'Subplan Name': 'CTE a', {usage}: 20", CreateNode("WorkTable Scan", $"'CTE Name': 'a', {usage}: 5")),
            CreateNode("CTE Scan", $"'CTE Name': 'a', 'Alias': 'x', {usage}: 30"),
            CreateNode("CTE Scan", $"'CTE Name': 'a', {usage}: 10"),
            CreateNode("CTE Scan", $"'CTE Name': 'b', {usage}: 4"),
            CreateNode("Subquery Scan", $"{usage}: 6")));

        Assert.Equal([0, 15, 5, 15, 5, 4, 6], root.Enumerate().Select(static x => x.SelfMs));
        Assert.Equal(new PlanObject { Table = "a", Alias = "x" }, root.Children[1].Target);
    }

    [Fact]
    public void TimeOfSubPlanIsSubtractedFromParent()
    {
        var root = ReadRoot(CreateNode("Seq Scan", "'Actual Total Time': 21, 'Actual Loops': 1", CreateNode("Aggregate", "'Parent Relationship': 'SubPlan', 'Subplan Name': 'SubPlan 1', 'Actual Total Time': 2, 'Actual Loops': 10")));

        Assert.Equal([1, 20], root.Enumerate().Select(static x => x.SelfMs));
    }

    [Theory]
    [InlineData("Seq Scan", "", PlanKind.TableScan)]
    [InlineData("Tid Range Scan", "", PlanKind.TableScan)]
    [InlineData("Index Scan", "", PlanKind.IndexScan)]
    [InlineData("Index Only Scan", "'Index Cond': '(a = 1)'", PlanKind.IndexSeek)]
    [InlineData("Bitmap Index Scan", "", PlanKind.IndexSeek)]
    [InlineData("Bitmap Heap Scan", "", PlanKind.Lookup)]
    [InlineData("Merge Join", "", PlanKind.Join)]
    [InlineData("WindowAgg", "", PlanKind.Aggregate)]
    [InlineData("Incremental Sort", "", PlanKind.Sort)]
    [InlineData("Limit", "", PlanKind.Limit)]
    [InlineData("ProjectSet", "", PlanKind.Compute)]
    [InlineData("BitmapOr", "", PlanKind.Union)]
    [InlineData("Memoize", "", PlanKind.Materialize)]
    [InlineData("Gather Merge", "", PlanKind.Exchange)]
    [InlineData("ModifyTable", "", PlanKind.Modify)]
    [InlineData("Function Scan", "", PlanKind.Function)]
    [InlineData("Values Scan", "", PlanKind.Constant)]
    [InlineData("Custom Scan", "", PlanKind.Other)]
    public void KindIsFound(string name, string values, PlanKind expected)
    {
        Assert.Equal(expected, ReadRoot(CreateNode(name, values)).Kind);
    }

    [Theory]
    [InlineData("'Parallel Aware': false, 'Partial Mode': 'Simple', 'Scan Direction': 'Forward'", null)]
    [InlineData("'Parallel Aware': true, 'Scan Direction': 'Backward'", "Parallel Backward")]
    [InlineData("'Partial Mode': 'Finalize', 'Strategy': 'Hashed'", "Finalize Hashed")]
    [InlineData("'Operation': 'Update'", "Update")]
    [InlineData("'Strategy': 'Sorted', 'Command': 'Except All'", "Sorted Except All")]
    public void DetailIsRead(string values, string? expected)
    {
        Assert.Equal(expected, ReadRoot(CreateNode("Seq Scan", values)).Detail);
    }

    [Theory]
    [InlineData("'Output': ['a']", null)]
    [InlineData("'Filter': '(a = 1)'", "a = 1")]
    [InlineData("'Filter': '((a = 1) AND (b = 2))'", "(a = 1) AND (b = 2)")]
    [InlineData("'Filter': '(a = 1) OR (b = 2)'", "(a = 1) OR (b = 2)")]
    [InlineData("'Filter': '(a = $$)$$)'", "a = $$)$$")]
    [InlineData("'Filter': 'active'", "active")]
    [InlineData("'Filter': '(a = 2)', 'Index Cond': '(a = 1)'", "(a = 1) AND (a = 2)")]
    [InlineData("'Hash Cond': '(a = b)', 'Join Filter': '(c = d)'", "(a = b) AND (c = d)")]
    [InlineData("'TID Cond': '(ctid = 1)'", "ctid = 1")]
    [InlineData("'One-Time Filter': 'false'", "false")]
    [InlineData("'Filter': '(a = 1)', 'Order By': '(p <-> q)'", "a = 1; (p <-> q)")]
    [InlineData("'Function Call': 'f(1)'", "f(1)")]
    [InlineData("'Cache Key': 'a.b', 'Cache Mode': 'logical'", "a.b")]
    [InlineData("'Filter': '(a > 1)', 'Group Key': ['a', 'b']", "a > 1; a, b")]
    [InlineData("'Sort Key': ['a', 'b DESC'], 'Presorted Key': ['a']", "a, b DESC")]
    [InlineData("'Window': 'w AS (ORDER BY a)'", "w AS (ORDER BY a)")]
    [InlineData("'Grouping Sets': [{'Hash Keys': [['a', 'b'], ['a']]}, {'Group Keys': [[]]}]", "GROUPING SETS ((a, b), (a), ())")]
    public void ConditionIsRead(string values, string? expected)
    {
        Assert.Equal(expected, ReadRoot(CreateNode("Seq Scan", values)).Condition);
    }

    [Theory]
    [InlineData("'Alias': '*VALUES*'", null)]
    [InlineData("'Function Name': 'f', 'Alias': 'x'", "f")]
    [InlineData("'Table Function Name': 'xmltable'", "xmltable")]
    [InlineData("'Tuplestore Name': 'n'", "n")]
    [InlineData("'Relations': '(a) INNER JOIN (b)'", "(a) INNER JOIN (b)")]
    public void TargetIsRead(string values, string? expected)
    {
        Assert.Equal(expected, ReadRoot(CreateNode("Function Scan", values)).Target?.Table);
    }

    [Fact]
    public void TargetWithoutTableIsRead()
    {
        Assert.Equal(new PlanObject { Index = "i" }, ReadRoot(CreateNode("Bitmap Index Scan", "'Index Name': 'i'")).Target);
    }

    [Fact]
    public void WarningsAreRead()
    {
        var root = ReadRoot(CreateNode(
            "Gather",
            "'Workers Planned': 4, 'Workers Launched': 2, 'Actual Loops': 1, 'Temp Written Blocks': 30",
            CreateNode("Sort", "'Actual Loops': 1, 'Temp Written Blocks': 30", CreateNode("Bitmap Heap Scan", "'Actual Loops': 1, 'Exact Heap Blocks': 5, 'Lossy Heap Blocks': 7, 'Temp Written Blocks': 0"))));

        Assert.Equal(["Workers Launched: 2 of 4", "Temporary files: 30 pages", "Lossy Heap Blocks: 7"], root.Enumerate().SelectMany(static x => x.Warnings));
        Assert.Empty(ReadRoot(CreateNode("Gather", "'Workers Planned': 2, 'Workers Launched': 2, 'Actual Loops': 1")).Warnings);
        Assert.Equal(3, ReadRoot(CreateNode("Gather", "'Workers Planned': 3")).Workers);
    }

    [Fact]
    public void RowsOfBitmapAreNotCounted()
    {
        Assert.Null(ReadRoot(CreateNode("BitmapAnd", "'Actual Rows': 0, 'Actual Loops': 1")).ActualRows);
    }

    [Fact]
    public void DeepPlanIsRead()
    {
        var node = CreateNode("Result");
        for (var i = 1; i < 494; i++)
        {
            node = CreateNode("Append", "'Actual Loops': 1", node);
        }

        Assert.Equal(494, ReadRoot(node).Enumerate().Count());
        Assert.ThrowsAny<JsonException>(() => ReadRoot(CreateNode("Append", string.Empty, node)));
    }

    private static string CreateNode(string name, string values = "", params string[] children) =>
        $$"""{"Node Type": "{{name}}"{{(values.Length == 0 ? string.Empty : $", {values.Replace('\'', '"')}")}}{{(children.Length == 0 ? string.Empty : $", \"Plans\": [{String.Join(',', children)}]")}}}""";

    private static PlanOperator ReadRoot(string node) => Assert.Single(Read($$"""[{"Plan": {{node}}}]""")).Statement.Root;

    private static IReadOnlyList<PlanEvent> Read(string text) => PostgresPlanReader.Read(PostgresStatementReader.Read("SELECT 1")[0], PlanMode.Actual, text);
}
