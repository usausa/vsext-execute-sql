namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using BeaverKnife.ExecuteSql.Core.Plans;

public sealed class SqlitePlanOperatorTests
{
    [Theory]
    [InlineData("SCAN t", PlanKind.TableScan, "SCAN", null, "t")]
    [InlineData("SCAN t LEFT-JOIN", PlanKind.TableScan, "SCAN", "LEFT-JOIN", "t")]
    [InlineData("SCAN main.a b", PlanKind.TableScan, "SCAN", null, "main.a b")]
    [InlineData("SCAN (subquery-2)", PlanKind.TableScan, "SCAN", null, "(subquery-2)")]
    [InlineData("SCAN t USING INDEX ix 1", PlanKind.IndexScan, "SCAN", "INDEX", "t", "ix 1")]
    [InlineData("SCAN t USING COVERING INDEX ix", PlanKind.IndexScan, "SCAN", "COVERING INDEX", "t", "ix")]
    [InlineData("SCAN t USING PRIMARY KEY", PlanKind.IndexScan, "SCAN", "PRIMARY KEY", "t")]
    [InlineData("SEARCH t USING INDEX ix (a=? AND b>?)", PlanKind.IndexSeek, "SEARCH", "INDEX", "t", "ix", "a=? AND b>?")]
    [InlineData("SEARCH t EXISTS USING COVERING INDEX ix (ANY(a) AND b=?) LEFT-JOIN", PlanKind.IndexSeek, "SEARCH", "EXISTS, COVERING INDEX, LEFT-JOIN", "t", "ix", "ANY(a) AND b=?")]
    [InlineData("SEARCH t USING INTEGER PRIMARY KEY (rowid=?)", PlanKind.IndexSeek, "SEARCH", "INTEGER PRIMARY KEY", "t", null, "rowid=?")]
    [InlineData("SEARCH t USING PRIMARY KEY (a=?)", PlanKind.IndexSeek, "SEARCH", "PRIMARY KEY", "t", null, "a=?")]
    [InlineData("SCAN f VIRTUAL TABLE INDEX 0:M1", PlanKind.Function, "SCAN", "VIRTUAL TABLE INDEX 0:M1", "f")]
    [InlineData("SCAN f VIRTUAL TABLE INDEX 1: LEFT-JOIN", PlanKind.Function, "SCAN", "VIRTUAL TABLE INDEX 1:, LEFT-JOIN", "f")]
    [InlineData("SCAN CONSTANT ROW", PlanKind.Constant, "SCAN", "CONSTANT ROW")]
    [InlineData("SCAN 2 CONSTANT ROWS", PlanKind.Constant, "SCAN", "2 CONSTANT ROWS")]
    [InlineData("USE TEMP B-TREE FOR ORDER BY", PlanKind.Sort, "USE TEMP B-TREE FOR ORDER BY")]
    [InlineData("USE TEMP B-TREE FOR LAST TERM OF ORDER BY", PlanKind.Sort, "USE TEMP B-TREE FOR LAST TERM OF ORDER BY")]
    [InlineData("USE TEMP B-TREE FOR GROUP BY", PlanKind.Aggregate, "USE TEMP B-TREE FOR GROUP BY")]
    [InlineData("USE TEMP B-TREE FOR count(DISTINCT)", PlanKind.Aggregate, "USE TEMP B-TREE FOR count(DISTINCT)")]
    [InlineData("BLOOM FILTER ON t (a=?)", PlanKind.Filter, "BLOOM FILTER", null, "t", null, "a=?")]
    [InlineData("CREATE BLOOM FILTER", PlanKind.Filter, "CREATE BLOOM FILTER")]
    [InlineData("USING INDEX ix FOR IN-OPERATOR", PlanKind.IndexSeek, "USING INDEX FOR IN-OPERATOR", null, null, "ix")]
    [InlineData("USING ROWID SEARCH ON TABLE t FOR IN-OPERATOR", PlanKind.IndexSeek, "USING ROWID SEARCH FOR IN-OPERATOR", null, "t")]
    [InlineData("MULTI-INDEX OR", PlanKind.Union, "MULTI-INDEX OR")]
    [InlineData("INDEX 2", PlanKind.Union, "INDEX 2")]
    [InlineData("COMPOUND QUERY", PlanKind.Union, "COMPOUND QUERY")]
    [InlineData("LEFT-MOST SUBQUERY", PlanKind.Union, "LEFT-MOST SUBQUERY")]
    [InlineData("UNION ALL", PlanKind.Union, "UNION ALL")]
    [InlineData("EXCEPT USING TEMP B-TREE", PlanKind.Union, "EXCEPT USING TEMP B-TREE")]
    [InlineData("MERGE (UNION ALL)", PlanKind.Union, "MERGE (UNION ALL)")]
    [InlineData("LEFT", PlanKind.Union, "LEFT")]
    [InlineData("SETUP", PlanKind.Union, "SETUP")]
    [InlineData("RECURSIVE STEP", PlanKind.Union, "RECURSIVE STEP")]
    [InlineData("MATERIALIZE s", PlanKind.Materialize, "MATERIALIZE", null, "s")]
    [InlineData("CO-ROUTINE s", PlanKind.Materialize, "CO-ROUTINE", null, "s")]
    [InlineData("LIST SUBQUERY 3", PlanKind.Materialize, "LIST SUBQUERY 3")]
    [InlineData("REUSE LIST SUBQUERY 3", PlanKind.Materialize, "REUSE LIST SUBQUERY 3")]
    [InlineData("REUSE SUBQUERY 3", PlanKind.Materialize, "REUSE SUBQUERY 3")]
    [InlineData("SCALAR SUBQUERY 1", PlanKind.Compute, "SCALAR SUBQUERY 1")]
    [InlineData("CORRELATED SCALAR SUBQUERY 1", PlanKind.Compute, "CORRELATED SCALAR SUBQUERY 1")]
    [InlineData("RIGHT-JOIN t", PlanKind.Join, "RIGHT-JOIN", null, "t")]
    [InlineData("SOMETHING NEW", PlanKind.Other, "SOMETHING NEW")]
    public void TextIsRead(string text, PlanKind kind, string name, string? detail = null, string? table = null, string? index = null, string? condition = null)
    {
        var actual = SqlitePlanOperator.Create(5, text);

        Assert.Equal((5, kind, name, detail, table, index, condition), (actual.Id, actual.Kind, actual.Name, actual.Detail, actual.Target?.Table, actual.Target?.Index, actual.Condition));
        Assert.Equal([new PlanProperty("Detail", text)], actual.Properties);
        Assert.Empty(actual.Warnings);
    }

    [Theory]
    [InlineData("SEARCH t USING AUTOMATIC COVERING INDEX (a=?)", "AUTOMATIC COVERING INDEX")]
    [InlineData("SEARCH t USING AUTOMATIC PARTIAL COVERING INDEX (a=?) LEFT-JOIN", "AUTOMATIC PARTIAL COVERING INDEX, LEFT-JOIN")]
    public void AutomaticIndexIsWarned(string text, string detail)
    {
        var actual = SqlitePlanOperator.Create(1, text);

        Assert.Equal((PlanKind.IndexSeek, detail, "t", null, "a=?"), (actual.Kind, actual.Detail, actual.Target?.Table, actual.Target?.Index, actual.Condition));
        Assert.Single(actual.Warnings);
    }
}
