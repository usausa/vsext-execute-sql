namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using BeaverKnife.ExecuteSql.Core.Syntax;

public sealed class RowLimitRuleTests
{
    [Theory]
    [InlineData("SELECT 1", false)]
    [InlineData("COMMIT", false)]
    [InlineData("BEGIN", true)]
    [InlineData("START TRANSACTION READ ONLY; SELECT 1", true)]
    [InlineData("BEGIN; COMMIT", false)]
    [InlineData("BEGIN; END", false)]
    [InlineData("BEGIN; ABORT WORK", false)]
    [InlineData("BEGIN; ROLLBACK", false)]
    [InlineData("BEGIN; COMMIT; BEGIN", true)]
    [InlineData("BEGIN; SAVEPOINT a; ROLLBACK TO a", true)]
    [InlineData("BEGIN; COMMIT AND CHAIN", true)]
    [InlineData("BEGIN; ROLLBACK PREPARED 'a'", true)]
    public void TransactionIsTracked(string sql, bool isInTransaction)
    {
        Assert.Equal(isInTransaction, PostgresStatementReader.Read(sql).Aggregate(false, static (current, x) => RowLimitRule.IsInTransaction(x.Text, SqlScanner.Scan(x.Text, SqlSyntax.Postgres).ToList(), current)));
    }
}
