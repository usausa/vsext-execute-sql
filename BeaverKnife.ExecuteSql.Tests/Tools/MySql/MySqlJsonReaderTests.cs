namespace BeaverKnife.ExecuteSql.Tools.MySql;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class MySqlJsonReaderTests
{
    [Fact]
    public void StatementIsRead()
    {
        const string Text =
            """
            {"query_block": {"select_id": 1, "cost_info": {"query_cost": "1966.15"}, "table": {
              "update": true, "table_name": "t", "partitions": ["p0", "p1"], "access_type": "range", "key": "ix",
              "rows_examined_per_scan": 200, "filtered": "33.50", "cost_info": {"read_cost": "24.25", "eval_cost": "1.50"} /* cost_info */,
              "attached_condition": "((`d`.`t`.`a` = '(') and (`d`.`t`.`b` = 1))"}}}
            """;

        var plan = MySqlJsonReader.Read(MySqlStatementReader.Read("-- a\nUPDATE t SET a = 1 ;")[0], Text)!;

        Assert.Equal((PlanMode.Estimated, "mysql-json", Text), (plan.Mode, plan.Format, plan.Raw));
        Assert.Equal(("UPDATE t SET a = 1", "UPDATE", 1966.15, null), (plan.Statement.Text, plan.Statement.Type, plan.Statement.Cost, plan.Statement.ElapsedMs));
        var root = plan.Statement.Root;
        Assert.Equal((0, PlanKind.Modify, "Update", new PlanObject { Table = "t" }), (root.Id, root.Kind, root.Name, root.Target));
        var table = Assert.Single(root.Children);
        Assert.Equal((1, PlanKind.IndexSeek, "Index range scan", new PlanObject { Table = "t", Index = "ix" }), (table.Id, table.Kind, table.Name, table.Target));
        Assert.Equal((67, 25.75, 25.75, null), (table.EstimatedRows, table.Cost, table.SelfCost, table.ActualRows));
        Assert.Equal("(`d`.`t`.`a` = '(') and (`d`.`t`.`b` = 1)", table.Condition);
        Assert.Contains(new PlanProperty("partitions", "p0, p1"), table.Properties);
    }

    [Theory]
    [InlineData("ALL", PlanKind.TableScan, "Table scan")]
    [InlineData("index", PlanKind.IndexScan, "Index scan")]
    [InlineData("range", PlanKind.IndexSeek, "Index range scan")]
    [InlineData("index_merge", PlanKind.IndexSeek, "Index merge")]
    [InlineData("fulltext", PlanKind.IndexSeek, "Full-text index search")]
    [InlineData("eq_ref", PlanKind.IndexSeek, "Index lookup")]
    public void AccessTypeIsRead(string access, PlanKind kind, string name)
    {
        var table = Assert.Single(ReadRoot($$$"""{"table": {"table_name": "t", "access_type": "{{{access}}}"}}""").Children);

        Assert.Equal((kind, name, null, null), (table.Kind, table.Name, table.EstimatedRows, table.Cost));
        Assert.Contains(new PlanProperty("access_type", access), table.Properties);
    }

    [Fact]
    public void MessageIsRead()
    {
        var root = ReadRoot("""{"select_id": 1, "message": "Impossible WHERE"}""", "DELETE FROM t WHERE false");

        Assert.Equal(("Delete", null), (root.Name, root.Target));
        Assert.Equal((PlanKind.Constant, "Impossible WHERE"), (root.Children[0].Kind, root.Children[0].Name));
        Assert.Equal("Deleting all rows", ReadRoot("""{"table": {"table_name": "t", "access_type": "ALL", "message": "Deleting all rows"}}""").Children[0].Detail);
    }

    [Fact]
    public void StepsAreRead()
    {
        var root = ReadRoot(
            """
            {"ordering_operation": {"using_filesort": true, "duplicates_removal": {"using_temporary_table": true, "grouping_operation": {"windowing": {"buffer_result": {
              "nested_loop": [{"table": {"table_name": "t", "access_type": "ALL"}}, {"table": {"table_name": "u", "access_type": "ref"}}]}}}}}}
            """);

        Assert.Equal(
            [PlanKind.Modify, PlanKind.Sort, PlanKind.Aggregate, PlanKind.Aggregate, PlanKind.Aggregate, PlanKind.Materialize, PlanKind.Join, PlanKind.TableScan, PlanKind.IndexSeek],
            root.Enumerate().Select(static x => x.Kind));
        Assert.Equal(["Update", "Sort", "Remove duplicates", "Group", "Window", "Temporary table", "Nested loop join", "Table scan", "Index lookup"], root.Enumerate().Select(static x => x.Name));
        Assert.Equal("t", root.Target?.Table);
        Assert.Equal(Enumerable.Range(0, 9), root.Enumerate().Select(static x => x.Id));
        Assert.Equal([new PlanProperty("using_filesort", "true")], root.Children[0].Properties);
    }

    [Fact]
    public void OrderOfIndexIsNotSorted()
    {
        var root = ReadRoot("""{"ordering_operation": {"using_filesort": false, "table": {"table_name": "t", "access_type": "index"}}}""");

        Assert.Equal(PlanKind.IndexScan, Assert.Single(root.Children).Kind);
    }

    [Fact]
    public void SubqueriesAreRead()
    {
        var root = ReadRoot(
            """
            {"table": {"table_name": "t", "access_type": "ALL",
              "attached_subqueries": [
                {"dependent": true, "query_block": {"select_id": 2, "table": {"table_name": "u", "access_type": "ALL"}}},
                {"table": {"table_name": "<materialized_subquery>", "access_type": "eq_ref", "materialized_from_subquery": {"query_block": {"select_id": 3, "table": {"table_name": "v", "access_type": "ALL"}}}}}]},
             "update_value_subqueries": [{"query_block": {"union_result": {"select_id": 6, "table_name": "<union4,5>", "query_specifications": [
               {"query_block": {"select_id": 4, "message": "No tables used"}}, {"query_block": {"select_id": 5, "message": "No tables used"}}]}}}]}
            """);

        Assert.Equal(
            [null, null, "Select #2 (attached subquery)", "attached subquery", "Select #3 (materialized)", "update value subquery", "Select #4", "Select #5"],
            root.Enumerate().Select(static x => x.Role));
        Assert.Equal(["t", "t", "u", "<materialized_subquery>", "v", null, null, null], root.Enumerate().Select(static x => x.Target?.Table));
        Assert.Equal((PlanKind.Union, "Union"), (root.Children[1].Kind, root.Children[1].Name));
        Assert.DoesNotContain(root.Children[0].Properties, static x => x.Name == "attached_subqueries");
    }

    [Fact]
    public void CostIsMissingWithoutTotal()
    {
        var root = ReadRoot("""{"table": {"table_name": "t", "access_type": "ALL", "attached_subqueries": [{"table": {"table_name": "u", "access_type": "ALL", "cost_info": {"read_cost": "1", "eval_cost": "2"}}}]}}""");

        Assert.All(root.Enumerate(), static x => Assert.Equal((null, null), (x.Cost, x.SelfCost)));
    }

    [Theory]
    [InlineData("intersect_result", "Intersect")]
    [InlineData("except_result", "Except")]
    public void SetOperationIsRead(string property, string name)
    {
        Assert.Equal((PlanKind.Union, name), (ReadRoot($$$"""{"{{{property}}}": {}}""").Children[0].Kind, ReadRoot($$$"""{"{{{property}}}": {}}""").Children[0].Name));
    }

    [Fact]
    public void PlanOfSecondVersionIsMissing()
    {
        Assert.Null(MySqlJsonReader.Read(MySqlStatementReader.Read("DELETE FROM t")[0], """{"query": "/* select#1 */", "operation": "<not executable by iterator executor>"}"""));
    }

    private static PlanOperator ReadRoot(string block, string sql = "UPDATE t SET a = 1") => MySqlJsonReader.Read(MySqlStatementReader.Read(sql)[0], $$"""{"query_block": {{block}}}""")!.Statement.Root;
}
