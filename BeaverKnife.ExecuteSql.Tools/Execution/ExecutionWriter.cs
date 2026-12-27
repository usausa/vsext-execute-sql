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

    private readonly int maxRows;

    private readonly int maxCellLength;

    private readonly Timer timer;

    private List<string?[]> pendingRows = new(MaxPendingRows);

    private List<CutCell> pendingCuts = [];

    private int resultCount;

    internal ExecutionWriter(IExecutionOutput output, int maxRows, int maxCellLength)
    {
        this.output = output;
        this.maxRows = maxRows;
        this.maxCellLength = maxCellLength == 0 ? Int32.MaxValue : maxCellLength;
        timer = new Timer(static x => ((ExecutionWriter)x!).OnTimer(), this, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        timer.Change(FlushInterval, Timeout.InfiniteTimeSpan);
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

    public async Task WriteResultAsync(DbDataReader reader, IReadOnlyList<ResultColumn> columns, Func<int, int, CellValue> readValue, CancellationToken cancellationToken)
    {
        var index = StartResult(columns);
        var cuts = new List<CutCell>();
        var count = 0L;
        long? total = null;
        try
        {
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                if ((maxRows > 0) && (count == maxRows))
                {
                    return;
                }

                var row = new string?[columns.Count];
                for (var i = 0; i < row.Length; i++)
                {
                    var value = readValue(i, maxCellLength);
                    row[i] = value.Text;
                    if (value.IsCut)
                    {
                        cuts.Add(new CutCell(0, i, value.Length));
                    }
                }

                AddRow(row, cuts);
                cuts.Clear();
                count++;
            }

            total = count;
        }
        finally
        {
            Write(new ResultSetEndEvent(index, count, total));
        }
    }

    private int StartResult(IReadOnlyList<ResultColumn> columns)
    {
        lock (sync)
        {
            var index = resultCount++;
            Write(new ResultSetEvent(index, columns));
            return index;
        }
    }

    private void AddRow(string?[] row, List<CutCell> cuts)
    {
        lock (sync)
        {
            foreach (var cut in cuts)
            {
                pendingCuts.Add(cut with { Row = pendingRows.Count });
            }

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

        output.Write(new RowsEvent(resultCount - 1, pendingRows) { Cut = pendingCuts });
        pendingRows = new List<string?[]>(MaxPendingRows);
        pendingCuts = [];
    }

    private void OnTimer()
    {
        try
        {
            lock (sync)
            {
                FlushRows();
            }
        }
        catch (IOException)
        {
            return;
        }

        timer.Change(FlushInterval, Timeout.InfiniteTimeSpan);
    }
}
