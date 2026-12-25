namespace BeaverKnife.ExecuteSql.Tools.Commands;

using BeaverKnife.ExecuteSql.Tools.Execution;

internal static class ExitCodes
{
    public const int Success = 0;

    public const int SqlError = 1;

    public const int Error = 2;

    public const int Canceled = 130;

    public static int FromOutcome(ExecutionOutcome outcome) => outcome switch
    {
        ExecutionOutcome.Succeeded => Success,
        ExecutionOutcome.SqlFailed => SqlError,
        ExecutionOutcome.Canceled => Canceled,
        _ => Error
    };
}
