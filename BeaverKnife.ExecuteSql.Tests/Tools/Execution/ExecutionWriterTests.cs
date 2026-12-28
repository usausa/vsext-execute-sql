namespace BeaverKnife.ExecuteSql.Tools.Execution;

using System.Collections.Concurrent;
using System.Data;
using System.Globalization;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Output;

public sealed class ExecutionWriterTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private static readonly ResultColumn[] Columns = [new("a", "INTEGER", ColumnKind.Number, null)];

    [Fact]
    public async Task RowsAreWrittenInGroups()
    {
        using var output = new FakeOutput();

        await WriteAsync(output, 250, static row => row.ToString(CultureInfo.InvariantCulture));

        Assert.All(output.Events.OfType<RowsEvent>(), static x => Assert.InRange(x.Rows.Count, 1, 100));
        Assert.Equal(Enumerable.Range(0, 250).Select(static x => x.ToString(CultureInfo.InvariantCulture)), output.Values);
        Assert.Equal(new ResultSetEndEvent(0, 250, 250), output.Events.Last());
    }

    [Fact]
    public async Task RowsAreWrittenWhileNextRowIsAwaited()
    {
        var count = 0;
        using var output = new FakeOutput { RowsWritten = () => Interlocked.Increment(ref count) };

        await WriteAsync(output, 4, row => SpinWait.SpinUntil(() => Volatile.Read(ref count) >= row, Limit).ToString());

        Assert.Equal(["True", "True", "True", "True"], output.Values);
    }

    [Fact]
    public async Task FailureOfOutputReachesCaller()
    {
        var written = new TaskCompletionSource();
        using var output = new FakeOutput
        {
            RowsWritten = () =>
            {
                written.TrySetResult();
                throw new IOException();
            }
        };

        await Assert.ThrowsAsync<IOException>(() => WriteAsync(output, 2, row => row < 1 ? "a" : written.Task.Wait(Limit).ToString()));
    }

    [Fact]
    public async Task ResultIsClosedWhenReadingFails()
    {
        using var output = new FakeOutput();

        await Assert.ThrowsAsync<InvalidOperationException>(() => WriteAsync(output, 3, static row => row < 2 ? "a" : throw new InvalidOperationException()));

        Assert.Equal(["a", "a"], output.Values);
        Assert.Equal(new ResultSetEndEvent(0, 2, null), output.Events.Last());
    }

    [Fact]
    public async Task ResultIsClosedBeforeReadingEnds()
    {
        using var output = new FakeOutput();
        var writer = new ExecutionWriter(output, 0, 0);
        await using var writerScope = writer.ConfigureAwait(true);
        var reader = new EndActionReader(2, () =>
        {
            writer.EndResult();
            writer.Write(new AffectedEvent(5, null));
        });
        await using var readerScope = reader.ConfigureAwait(true);

        await writer.WriteResultAsync(reader, Columns, static (_, _) => new CellValue("a", 1), TestContext.Current.CancellationToken);
        writer.EndResult();

        Assert.Equal(["a", "a"], output.Values);
        Assert.Equal([new ResultSetEndEvent(0, 2, 2), new AffectedEvent(5, null)], output.Events.TakeLast(2));
    }

    [Fact]
    public async Task ResultWithErrorHasNoTotal()
    {
        using var output = new FakeOutput();
        var writer = new ExecutionWriter(output, 0, 0);
        await using var writerScope = writer.ConfigureAwait(true);
        var reader = new EndActionReader(2, () => writer.Write(new ErrorEvent("8134", "a")));
        await using var readerScope = reader.ConfigureAwait(true);

        await writer.WriteResultAsync(reader, Columns, static (_, _) => new CellValue("a", 1), TestContext.Current.CancellationToken);

        Assert.Equal([new ErrorEvent("8134", "a"), new ResultSetEndEvent(0, 2, null)], output.Events.TakeLast(2));
    }

    [Theory]
    [InlineData(3, 0, 3, 3L)]
    [InlineData(3, 1, 1, null)]
    [InlineData(3, 2, 2, null)]
    [InlineData(3, 3, 3, 3L)]
    [InlineData(3, 4, 3, 3L)]
    [InlineData(0, 1, 0, 0L)]
    [InlineData(250, 100, 100, null)]
    [InlineData(250, 150, 150, null)]
    public async Task RowsAreLimited(int count, int maxRows, int rows, long? total)
    {
        using var output = new FakeOutput();

        await WriteAsync(output, count, row => row < rows ? row.ToString(CultureInfo.InvariantCulture) : throw new InvalidOperationException(), maxRows);

        Assert.Equal(Enumerable.Range(0, rows).Select(static x => x.ToString(CultureInfo.InvariantCulture)), output.Values);
        Assert.Equal(new ResultSetEndEvent(0, rows, total), output.Events.Last());
    }

    [Fact]
    public async Task CutValuesHavePositionInGroup()
    {
        using var output = new FakeOutput();

        await WriteAsync(output, 250, static row => row.ToString(CultureInfo.InvariantCulture), readLength: static row => row is 0 or 99 or 100 or 249 ? 1000 + row : 0);

        Assert.Equal(
            [("0", 1000L), ("99", 1099L), ("100", 1100L), ("249", 1249L)],
            output.Events.OfType<RowsEvent>().SelectMany(static x => x.Cut.Select(y => (x.Rows[y.Row][y.Column], y.Length))));
    }

    private static async Task WriteAsync(FakeOutput output, int count, Func<int, string?> readRow, int maxRows = 0, Func<int, long>? readLength = null)
    {
        using var table = new DataTable();
        table.Columns.Add("a", typeof(int));
        for (var i = 0; i < count; i++)
        {
            table.Rows.Add(i);
        }

        var reader = table.CreateDataReader();
        await using var readerScope = reader.ConfigureAwait(true);
        var writer = new ExecutionWriter(output, maxRows, 0);
        await using var writerScope = writer.ConfigureAwait(true);
        await writer.WriteResultAsync(reader, Columns, CreateReadValue(reader, readRow, readLength), TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    private static Func<int, int, CellValue> CreateReadValue(DataTableReader reader, Func<int, string?> readRow, Func<int, long>? readLength) =>
        (_, _) => new CellValue(readRow(reader.GetInt32(0)), readLength?.Invoke(reader.GetInt32(0)) ?? 0);

    private sealed class FakeOutput : IExecutionOutput
    {
        public ConcurrentQueue<ExecutionEvent> Events { get; } = [];

        public Action RowsWritten { get; init; } = static () => { };

        public IEnumerable<string?> Values => Events.OfType<RowsEvent>().SelectMany(static x => x.Rows).Select(static x => x[0]);

        public void Dispose()
        {
        }

        public void Write(ExecutionEvent value)
        {
            Events.Enqueue(value);
            if (value is RowsEvent)
            {
                RowsWritten();
            }
        }
    }
}
