namespace BeaverKnife.ExecuteSql.Tools.Execution;

using System.Data.Common;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Output;

public sealed class ExecutionWriter : IAsyncDisposable
{
    private const int MaxPendingRows = 100;

    private static readonly TimeSpan FlushInterval = TimeSpan.FromMilliseconds(50);

    private readonly Lock sync = new();

    private readonly IExecutionOutput output;

    private readonly Timer timer;

    private List<string?[]> pendingRows = new(MaxPendingRows);

    private int resultCount;

    internal ExecutionWriter(IExecutionOutput output)
    {
        this.output = output;
        timer = new Timer(static x => ((ExecutionWriter)x!).OnTimer(), this, FlushInterval, FlushInterval);
    }

    public bool HasErrors { get; private set; }

    public ValueTask DisposeAsync() => timer.DisposeAsync();

    public void Write(ExecutionEvent value)
    {
        lock (sync)
        {
            FlushRows();
            HasErrors |= value is ErrorEvent;
            output.Write(value);
        }
    }

    public async Task WriteResultAsync(DbDataReader reader, IReadOnlyList<ResultColumn> columns, Func<int, string?> readValue, CancellationToken cancellationToken)
    {
        var index = resultCount;
        resultCount++;
        Write(new ResultSetEvent(index, columns));
        var count = 0L;
        long? total = null;
        try
        {
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var row = new string?[columns.Count];
                for (var i = 0; i < row.Length; i++)
                {
                    row[i] = readValue(i);
                }

                AddRow(row);
                count++;
            }

            total = count;
        }
        finally
        {
            Write(new ResultSetEndEvent(index, count, total));
        }
    }

    private void AddRow(string?[] row)
    {
        lock (sync)
        {
            pendingRows.Add(row);
            if (pendingRows.Count == MaxPendingRows)
            {
                FlushRows();
            }
        }
    }

    private void FlushRows()
    {
        if (pendingRows.Count == 0)
        {
            return;
        }

        output.Write(new RowsEvent(resultCount - 1, pendingRows));
        pendingRows = new List<string?[]>(MaxPendingRows);
    }

    private void OnTimer()
    {
        if (!sync.TryEnter())
        {
            return;
        }

        try
        {
            FlushRows();
        }
        catch (IOException)
        {
            timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
        finally
        {
            sync.Exit();
        }
    }
}
