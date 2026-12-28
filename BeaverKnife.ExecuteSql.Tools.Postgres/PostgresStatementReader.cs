namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal static class PostgresStatementReader
{
    public static IReadOnlyList<ExecutionUnit> Read(string sql) => StatementReader.Read(sql, SqlSyntax.Postgres, new StatementBoundary().IsEnd);
}
