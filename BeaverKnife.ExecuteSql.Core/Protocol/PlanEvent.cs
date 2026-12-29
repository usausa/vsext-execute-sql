namespace BeaverKnife.ExecuteSql.Core.Protocol;

using BeaverKnife.ExecuteSql.Core.Plans;

public sealed record PlanEvent(PlanMode Mode, string Format, string Raw, PlanStatement Statement) : ExecutionEvent;
