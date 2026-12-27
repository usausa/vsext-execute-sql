namespace BeaverKnife.ExecuteSql.Tools.Execution;

public interface IDatabaseSession : IAsyncDisposable
{
    string Server { get; }

    Task ExecuteAsync(ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken);

    Task<bool> RollbackAsync();
}
