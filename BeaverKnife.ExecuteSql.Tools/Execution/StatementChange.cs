namespace BeaverKnife.ExecuteSql.Tools.Execution;

public readonly record struct StatementChange(string Keyword, bool IsWithoutWhere);
