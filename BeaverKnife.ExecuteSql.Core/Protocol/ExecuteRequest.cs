namespace BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class ExecuteRequest
{
    public required int Id { get; init; }

    public required string ConnectionString { get; init; }

    public required string BaseDirectory { get; init; }

    public required string Sql { get; init; }

    public required int MaxRows { get; init; }

    public required int MaxCellLength { get; init; }

    public required int CommandTimeout { get; init; }

    public required PlanMode Plan { get; init; }

    public required ConfirmMode Confirm { get; init; }

    public required bool ContinueOnError { get; init; }
}
