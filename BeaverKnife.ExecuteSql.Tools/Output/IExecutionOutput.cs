namespace BeaverKnife.ExecuteSql.Tools.Output;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal interface IExecutionOutput
{
    void Write(ExecutionEvent value);
}
