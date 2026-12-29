namespace BeaverKnife.ExecuteSql.Tools.MySql;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class MySqlTreeReaderTests
{
    [Fact]
    public void StatementIsRead()
    {
        const string text = "-> Rows fetched before execution  (cost=0.5..1.5 rows=1) (actual time=551e-6..0.25 rows=1 loops=1)\n";

        var plan = MySqlTreeReader.Read(MySqlStatementReader.Read("-- a\nWITH a AS (SELECT 1)\nSELECT * FROM a ;")[0], PlanMode.Actual, text)!;

        Assert.Equal((PlanMode.Actual, "mysql-tree", text), (plan.Mode, plan.Format, plan.Raw));
        Assert.Equal(("WITH a AS (SELECT 1)\nSELECT * FROM a", "SELECT", 1.5, 0.25), (plan.Statement.Text, plan.Statement.Type, plan.Statement.Cost, plan.Statement.ElapsedMs));
        var root = plan.Statement.Root;
        Assert.Equal((0, PlanKind.Constant, "Rows fetched before execution", null), (root.Id, root.Kind, root.Name, root.Role));
        Assert.Equal([new PlanProperty("operation", text[3..^1])], root.Properties);
    }

    [Fact]
    public void ValuesAreTotals()
    {
        var root = ReadRoot(
            "-> Nested loop inner join  (cost=1.5..100 rows=1.2e+3) (actual time=1..50.1234 rows=30 loops=1)",
            "    -> Table scan on t  (cost=0..10 rows=10) (actual time=0.5..5 rows=10 loops=1)",
            "    -> Index lookup on u using ix (a=t.id)  (cost=0.1..2 rows=1.5) (actual time=1..2.5 rows=2.5 loops=10)");

        Assert.Equal((100, 88, 1200, 30), (root.Cost, root.SelfCost, root.EstimatedRows, root.ActualRows));
        Assert.Equal((1, 50.123, 20.123), (root.Loops, root.ElapsedMs, root.SelfMs));
        var lookup = root.Children[1];
        Assert.Equal((2, 2, 15, 25), (lookup.Cost, lookup.SelfCost, lookup.EstimatedRows, lookup.ActualRows));
        Assert.Equal((10, 25, 25), (lookup.Loops, lookup.ElapsedMs, lookup.SelfMs));
        Assert.Equal([0, 1, 2], root.Enumerate().Select(static x => x.Id));
    }

    [Fact]
    public void MissingValuesAreRead()
    {
        var root = ReadRoot(
            "-> Insert into u",
            "    -> Stream results",
            "        -> Filter: (t.a > 1)  (cost=2 rows=3) (actual time=1..4 rows=3 loops=1)",
            "            -> Table scan on t  (cost=2 rows=9) (never executed)");

        Assert.Equal((null, null, null, null), (root.Cost, root.ActualRows, root.ElapsedMs, root.SelfMs));
        var scan = root.Children[0].Children[0].Children[0];
        Assert.Equal((9, 0, 0, 0, 0), (scan.EstimatedRows, scan.ActualRows, scan.Loops, scan.ElapsedMs, scan.SelfMs));
        Assert.Equal((2d, 4d), (Read("-> Insert into u\n    -> Table scan on t  (cost=2 rows=3) (actual time=1..4 rows=3 loops=1)\n").Cost, Read("-> Insert into u\n    -> Table scan on t  (cost=2 rows=3) (actual time=1..4 rows=3 loops=1)\n").ElapsedMs));
        Assert.Equal((null, null), (Read("-> Insert into u\n    -> Table scan on t\n").Cost, Read("-> Insert into u\n    -> Table scan on t\n").ElapsedMs));
    }

    [Fact]
    public void HeadingBecomesRole()
    {
        var root = ReadRoot(
            "-> Inner hash join (t.a = u.a)  (cost=2 rows=3)",
            "    -> Table scan on t  (cost=1 rows=1)",
            "    -> Hash",
            "        -> Table scan on u  (cost=1 rows=1)",
            "            -> Materialize recursive CTE c with deduplication",
            "                -> Repeat until convergence",
            "                    -> Scan new records on c",
            "                -> Table scan on v",
            "    -> Table scan on x");

        Assert.Equal([null, null, "Hash", null, "Repeat until convergence", null, null], root.Enumerate().Select(static x => x.Role));
        Assert.Equal(["t", "u", "x"], root.Children.Select(static x => x.Target?.Table));
        Assert.Equal(["c", "v"], root.Children[1].Children[0].Children.Select(static x => x.Target?.Table));
    }

    [Theory]
    [InlineData("Batch input rows")]
    [InlineData("Limit table size: 10 unique row(s)")]
    [InlineData("Disable deduplication")]
    [InlineData("Limit table size: 10 row(s), Disable deduplication")]
    public void HeadingIsRead(string heading)
    {
        var child = Assert.Single(ReadRoot("-> Union materialize with deduplication", $"    -> {heading}", "        -> Table scan on t").Children);

        Assert.Equal((heading, "Table scan"), (child.Role, child.Name));
    }

    [Fact]
    public void TimeOfHashIsSubtracted()
    {
        var root = ReadRoot(
            "-> Inner hash join (t.a = u.a)  (cost=9 rows=3) (actual time=1..10 rows=3 loops=1)",
            "    -> Table scan on t  (cost=2 rows=1) (actual time=1..2 rows=3 loops=1)",
            "    -> Hash",
            "        -> Table scan on u  (cost=3 rows=1) (actual time=1..5 rows=3 loops=1)");

        Assert.Equal((3, 4), (root.SelfMs, root.SelfCost));
    }

    [Fact]
    public void TimeOfSubqueryIsCountedOnce()
    {
        var statement = Read(
            "-> Filter: ((t.a > (select #3)) and (t.b < 5))  (cost=1 rows=3) (actual time=1..10 rows=3 loops=1)\n" +
            "    -> Table scan on t  (cost=1 rows=9) (actual time=1..2 rows=9 loops=1)\n" +
            "-> Select #2 (subquery in projection; run only once)\n" +
            "    -> Aggregate: max(u.v)  (cost=1 rows=1) (actual time=1..4 rows=1 loops=1)\n" +
            "        -> Table scan on u  (cost=1 rows=9) (actual time=1..3 rows=9 loops=1)\n" +
            "-> Select #3 (subquery in condition; run only once)\n" +
            "    -> Table scan on w  (cost=1 rows=1) (actual time=1..5 rows=1 loops=1)\n");

        Assert.Equal((14, 1), (statement.ElapsedMs, statement.Cost));
        Assert.Equal([3, 2, 1, 3, 5], statement.Root.Enumerate().Select(static x => x.SelfMs));
        Assert.Equal([null, "Select #2 (subquery in projection; run only once)", "Select #3 (subquery in condition; run only once)"], statement.Root.Children.Select(static x => x.Role));
        Assert.Equal("(t.a > (select #3)) and (t.b < 5)", statement.Root.Condition);
    }

    [Fact]
    public void TimeOfSubqueryIsSubtractedFromLongestOperator()
    {
        var root = ReadRoot(
            "-> Sort: (select #2)  (actual time=9..10 rows=3 loops=1)",
            "    -> Filter: (t.a > (select #2))  (actual time=1..9 rows=3 loops=1)",
            "        -> Table scan on t  (actual time=1..2 rows=9 loops=1)",
            "-> Select #2 (subquery in condition; run only once)",
            "    -> Table scan on u  (actual time=1..5 rows=1 loops=1)");

        Assert.Equal([1, 2, 2, 5], root.Enumerate().Select(static x => x.SelfMs));
    }

    [Theory]
    [InlineData("Table scan on t", PlanKind.TableScan, "Table scan", null, "t", null, null)]
    [InlineData("Sample scan on t", PlanKind.TableScan, "Sample scan", null, "t", null, null)]
    [InlineData("Table scan on <temporary>", PlanKind.TableScan, "Table scan", null, "<temporary>", null, null)]
    [InlineData("Index scan on t using ix (reverse)", PlanKind.IndexScan, "Index scan", "reverse", "t", "ix", null)]
    [InlineData("Covering index scan on t using PRIMARY", PlanKind.IndexScan, "Covering index scan", null, "t", "PRIMARY", null)]
    [InlineData("Index range scan on t using ix over (1 < a < 5) OR (9 < a)", PlanKind.IndexSeek, "Index range scan", null, "t", "ix", "(1 < a < 5) OR (9 < a)")]
    [InlineData("Index range scan on t using ix over (a = 1), with index condition: (t.b = 2)", PlanKind.IndexSeek, "Index range scan", null, "t", "ix", "(a = 1), with index condition: (t.b = 2)")]
    [InlineData("Index range scan on t (re-planned for each iteration)", PlanKind.IndexSeek, "Index range scan", "re-planned for each iteration", "t", null, null)]
    [InlineData("Covering index skip scan for grouping on t using ix over (a = 1)", PlanKind.IndexSeek, "Covering index skip scan for grouping", null, "t", "ix", "a = 1")]
    [InlineData("Single-row covering index lookup on t using ix (a = u.a)", PlanKind.IndexSeek, "Single-row covering index lookup", null, "t", "ix", "a = u.a")]
    [InlineData("Multi-range index lookup on t using ix (a = u.a)", PlanKind.IndexSeek, "Multi-range index lookup", null, "t", "ix", "a = u.a")]
    [InlineData("Full-text index search on t using ix (b = 'a')", PlanKind.IndexSeek, "Full-text index search", null, "t", "ix", "b = 'a'")]
    [InlineData("Index lookup on t using ix (b = 'x\ny')", PlanKind.IndexSeek, "Index lookup", null, "t", "ix", "b = 'x\ny'")]
    [InlineData("Index scan on t using ix, with index condition: (t.a = 1)", PlanKind.IndexScan, "Index scan", null, "t", "ix", "with index condition: (t.a = 1)")]
    [InlineData("Constant row from t", PlanKind.Constant, "Constant row", null, "t", null, null)]
    [InlineData("Count rows in t", PlanKind.Aggregate, "Count rows", null, "t", null, null)]
    [InlineData("Update t (buffered)", PlanKind.Modify, "Update", "buffered", "t", null, null)]
    [InlineData("Update t (immediate), u (buffered)", PlanKind.Modify, "Update", "immediate buffered", "t, u", null, null)]
    [InlineData("Update t (buffered), u (buffered)", PlanKind.Modify, "Update", "buffered", "t, u", null, null)]
    [InlineData("Delete from t (immediate)", PlanKind.Modify, "Delete", "immediate", "t", null, null)]
    [InlineData("Insert into t", PlanKind.Modify, "Insert", null, "t", null, null)]
    [InlineData("Replace into t", PlanKind.Modify, "Replace", null, "t", null, null)]
    [InlineData("Filter: (t.a = 'x\ny: (z')", PlanKind.Filter, "Filter", null, null, null, "t.a = 'x\ny: (z'")]
    [InlineData("Sort: t.a DESC, limit input to 3 row(s) per chunk", PlanKind.Sort, "Sort", null, null, null, "t.a DESC, limit input to 3 row(s) per chunk")]
    [InlineData("Limit/Offset: 3/2 row(s)", PlanKind.Limit, "Limit/Offset", null, null, null, "3/2 row(s)")]
    [InlineData("Group aggregate (computed in earlier step): t.a", PlanKind.Aggregate, "Group aggregate (computed in earlier step)", null, null, null, "t.a")]
    [InlineData("Group (no aggregates)", PlanKind.Aggregate, "Group", "no aggregates", null, null, null)]
    [InlineData("Window aggregate with buffering: sum(t.a) OVER (ORDER BY t.b )", PlanKind.Aggregate, "Window aggregate with buffering", null, null, null, "sum(t.a) OVER (ORDER BY t.b )")]
    [InlineData("Remove duplicate (t, u) rows using temporary table (weedout)", PlanKind.Aggregate, "Remove duplicate (t, u) rows using temporary table", "weedout", null, null, null)]
    [InlineData("Inner hash join (no condition)", PlanKind.Join, "Inner hash join", null, null, null, null)]
    [InlineData("Left hash join (u.a = t.a), extra conditions: (u.b > 1)", PlanKind.Join, "Left hash join", null, null, null, "(u.a = t.a), extra conditions: (u.b > 1)")]
    [InlineData("Nested loop antijoin", PlanKind.Join, "Nested loop antijoin", null, null, null, null)]
    [InlineData("Union all materialize", PlanKind.Union, "Union all materialize", null, null, null, null)]
    [InlineData("Intersect rows sorted by row ID", PlanKind.Union, "Intersect rows sorted by row ID", null, null, null, null)]
    [InlineData("Append", PlanKind.Union, "Append", null, null, null, null)]
    [InlineData("Materialize CTE c if needed (query plan printed elsewhere)", PlanKind.Materialize, "Materialize CTE c if needed", "query plan printed elsewhere", null, null, null)]
    [InlineData("Zero rows (Impossible WHERE)", PlanKind.Constant, "Zero rows", "Impossible WHERE", null, null, null)]
    [InlineData("Fill information schema table ENGINES", PlanKind.Other, "Fill information schema table ENGINES", null, null, null, null)]
    public void OperatorIsRead(string operation, PlanKind kind, string name, string? detail, string? table, string? index, string? condition)
    {
        foreach (var values in new[] { string.Empty, "  (cost=1..2 rows=3)", "  (cost=2 rows=3) (actual time=1..2 rows=3 loops=1)", "  (never executed)" })
        {
            var value = ReadRoot($"-> {operation}{values}");

            Assert.Equal((kind, name, detail), (value.Kind, value.Name, value.Detail));
            Assert.Equal((table, index), (value.Target?.Table, value.Target?.Index));
            Assert.Equal(condition, value.Condition);
        }
    }

    [Fact]
    public void PlanThatIsNotExecutableIsMissing()
    {
        Assert.Null(MySqlTreeReader.Read(MySqlStatementReader.Read("DELETE FROM t")[0], PlanMode.Actual, "-> <not executable by iterator executor>\n"));
        Assert.Equal("t.a = '-> <not executable by iterator executor>'", ReadRoot("-> Filter: (t.a = '-> <not executable by iterator executor>')").Condition);
    }

    private static PlanOperator ReadRoot(params string[] lines) => Read(String.Join('\n', lines) + "\n").Root;

    private static PlanStatement Read(string text) => MySqlTreeReader.Read(MySqlStatementReader.Read("SELECT 1")[0], PlanMode.Actual, text)!.Statement;
}
