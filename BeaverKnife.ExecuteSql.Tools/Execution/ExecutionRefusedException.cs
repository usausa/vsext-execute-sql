namespace BeaverKnife.ExecuteSql.Tools.Execution;

public abstract class ExecutionRefusedException : Exception
{
    protected ExecutionRefusedException(ExecutionUnit unit, string message, Exception? innerException)
        : base(message, innerException)
    {
        Unit = unit;
    }

    public ExecutionUnit Unit { get; }
}
