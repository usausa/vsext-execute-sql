namespace BeaverKnife.ExecuteSql.Tools.Output;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal static class ExecutionOutputExtensions
{
    public static void WriteFailure(this IExecutionOutput output, IEnumerable<ErrorEvent> errors)
    {
        foreach (var error in errors)
        {
            output.Write(error);
        }

        output.Write(new EndEvent(ExecutionStatus.Error, 0));
    }
}
