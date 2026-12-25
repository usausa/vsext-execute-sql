namespace BeaverKnife.ExecuteSql.Tools.Output;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal interface IExecutionOutput : IDisposable
{
    void Write(ExecutionEvent value);
}
