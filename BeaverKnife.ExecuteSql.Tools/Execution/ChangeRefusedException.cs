namespace BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class ChangeRefusedException : ExecutionRefusedException
{
    public ChangeRefusedException(ExecutionUnit unit, Exception innerException)
        : base(unit, innerException.Message, innerException)
    {
    }
}
