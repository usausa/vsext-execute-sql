namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class PlanRetryRuleTests
{
    private const string Denied = "SHOWPLAN permission denied in database 'a'.";

    [Theory]
    [InlineData("SELECT a FROM t;")]
    [InlineData("INSERT INTO t SELECT 1; UPDATE t SET a = 1; DELETE t; MERGE t USING u ON 1 = 1 WHEN MATCHED THEN DELETE;")]
    [InlineData("SELECT a INTO #u FROM t;")]
    [InlineData("SELECT a FROM t FOR XML AUTO;")]
    [InlineData("SET STATISTICS IO, TIME ON; SELECT a FROM t; SET STATISTICS IO, TIME OFF;")]
    [InlineData("SELECT 1;\nGO\nSELECT 2;\nGO\nUPDATE t SET a = 1;\nGO\nCREATE TABLE u (a int);", 2)]
    public void StatementCanBeExecutedAgain(string sql, int index = 0)
    {
        Assert.True(CanRetry(sql, index));
    }

    [Theory]
    [InlineData("CREATE TABLE u (a int); SELECT a FROM u;")]
    [InlineData("EXEC p;")]
    [InlineData("p;")]
    [InlineData("INSERT t EXEC p;")]
    [InlineData("TRUNCATE TABLE t; INSERT t VALUES (1);")]
    [InlineData("SELECT NEXT VALUE FOR s FROM t;")]
    [InlineData("CREATE TABLE u (a int);\nGO\nSELECT 1;\nGO\nSELECT a FROM u;", 2)]
    [InlineData("SET STATISTICS XML OFF;\nGO\nUPDATE t SET a = 1;\nGO\nSET STATISTICS IO, XML ON;\nGO\nSELECT a FROM t;", 3)]
    public void StatementAfterChangeWithoutPlanIsNotExecutedAgain(string sql, int index = 0)
    {
        Assert.False(CanRetry(sql, index));
    }

    [Theory]
    [InlineData(PlanMode.Estimated, 262, Denied, false)]
    [InlineData(PlanMode.None, 262, Denied, false)]
    [InlineData(PlanMode.Actual, 229, Denied, false)]
    [InlineData(PlanMode.Actual, 262, "CREATE TABLE permission denied in database 'a'.", false)]
    [InlineData(PlanMode.Actual, 262, Denied, true)]
    public void OtherErrorIsNotRefusalOfPlan(PlanMode mode, int number, string message, bool hasPlans)
    {
        Assert.False(CanRetry("SELECT 1", 0, mode, number, message, hasPlans));
    }

    private static bool CanRetry(string sql, int index, PlanMode mode = PlanMode.Actual, int number = 262, string message = Denied, bool hasPlans = false)
    {
        var units = BatchReader.Read(sql);
        return new PlanRetryRule(units, mode).CanRetry(units[index], number, message, hasPlans);
    }
}
