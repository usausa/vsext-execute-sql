namespace BeaverKnife.ExecuteSql.Tools.Output;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal interface IExecutionOutput : IDisposable
{
    bool CanRestart { get; }

    void Write(ExecutionEvent value);
}
