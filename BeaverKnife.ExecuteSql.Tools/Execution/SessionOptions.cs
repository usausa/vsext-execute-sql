namespace BeaverKnife.ExecuteSql.Tools.Execution;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed record SessionOptions(PlanMode Plan, bool IsReadOnly, int CommandTimeout);
