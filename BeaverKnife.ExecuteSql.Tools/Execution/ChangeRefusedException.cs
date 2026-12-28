namespace BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class ChangeRefusedException : Exception
{
    public ChangeRefusedException(ExecutionUnit unit, Exception innerException)
        : base(innerException.Message, innerException)
    {
        Unit = unit;
    }

    public ExecutionUnit Unit { get; }
}
