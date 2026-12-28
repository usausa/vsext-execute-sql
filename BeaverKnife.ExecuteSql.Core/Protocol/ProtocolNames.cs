namespace BeaverKnife.ExecuteSql.Core.Protocol;

internal static class ProtocolNames
{
    public static NameTable<PlanMode> PlanModes { get; } = new(
        ("none", PlanMode.None),
        ("estimated", PlanMode.Estimated),
        ("actual", PlanMode.Actual));

    public static NameTable<ConfirmMode> ConfirmModes { get; } = new(
        ("withoutWhere", ConfirmMode.WithoutWhere),
        ("changes", ConfirmMode.Changes),
        ("never", ConfirmMode.Never));

    public static NameTable<ConfirmReason> ConfirmReasons { get; } = new(
        ("withoutWhere", ConfirmReason.WithoutWhere),
        ("changes", ConfirmReason.Changes),
        ("refused", ConfirmReason.Refused));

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
