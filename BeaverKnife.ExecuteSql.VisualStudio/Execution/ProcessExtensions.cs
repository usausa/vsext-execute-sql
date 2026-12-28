namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using System.Diagnostics;

internal static class ProcessExtensions
{
    public static void Terminate(this Process process)
    {
        try
        {
            process.Kill(true);
        }
        catch (AggregateException)
        {
        }
    }
}
