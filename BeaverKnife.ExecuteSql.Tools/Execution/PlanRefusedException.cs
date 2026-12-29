namespace BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class PlanRefusedException : ExecutionRefusedException
{
    public PlanRefusedException(ExecutionUnit unit, string message)
        : base(unit, message, null)
    {
    }
}
