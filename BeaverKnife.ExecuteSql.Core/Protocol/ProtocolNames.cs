namespace BeaverKnife.ExecuteSql.Core.Protocol;

using BeaverKnife.ExecuteSql.Core.Plans;

internal static class ProtocolNames
{
    public static NameTable<PlanMode> PlanModes { get; } = new(
        ("none", PlanMode.None),
        ("estimated", PlanMode.Estimated),
        ("actual", PlanMode.Actual));

    public static NameTable<PlanKind> PlanKinds { get; } = new(
        ("other", PlanKind.Other),
        ("tableScan", PlanKind.TableScan),
        ("indexScan", PlanKind.IndexScan),
        ("indexSeek", PlanKind.IndexSeek),
        ("lookup", PlanKind.Lookup),
        ("join", PlanKind.Join),
        ("aggregate", PlanKind.Aggregate),
        ("sort", PlanKind.Sort),
        ("limit", PlanKind.Limit),
        ("filter", PlanKind.Filter),
        ("compute", PlanKind.Compute),
        ("union", PlanKind.Union),
        ("materialize", PlanKind.Materialize),
        ("exchange", PlanKind.Exchange),
        ("modify", PlanKind.Modify),
        ("function", PlanKind.Function),
        ("constant", PlanKind.Constant));

    public static NameTable<ConfirmMode> ConfirmModes { get; } = new(
        ("withoutWhere", ConfirmMode.WithoutWhere),
        ("changes", ConfirmMode.Changes),
        ("never", ConfirmMode.Never));

    public static NameTable<ConfirmReason> ConfirmReasons { get; } = new(
        ("withoutWhere", ConfirmReason.WithoutWhere),
        ("changes", ConfirmReason.Changes),
        ("refused", ConfirmReason.Refused),
        ("planRefused", ConfirmReason.PlanRefused));

    public static NameTable<ColumnKind> ColumnKinds { get; } = new(
        ("text", ColumnKind.Text),
        ("number", ColumnKind.Number));

    public static NameTable<MessageSeverity> MessageSeverities { get; } = new(
        ("info", MessageSeverity.Info),
        ("warning", MessageSeverity.Warning));

    public static NameTable<ExecutionStatus> ExecutionStatuses { get; } = new(
        ("ok", ExecutionStatus.Ok),
        ("error", ExecutionStatus.Error),
        ("canceled", ExecutionStatus.Canceled));
}
