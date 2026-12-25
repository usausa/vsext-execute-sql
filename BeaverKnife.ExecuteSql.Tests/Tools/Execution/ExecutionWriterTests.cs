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
        using var written = new ManualResetEventSlim();
        using var output = new FakeOutput { RowsWritten = written.Set };

        await WriteAsync(output, 3, row => row < 2 ? "a" : written.Wait(Limit).ToString());

        Assert.Equal(["a", "a", "True"], output.Values);
    }

    [Fact]
    public async Task FailureOfOutputReachesCaller()
    {
        using var written = new ManualResetEventSlim();
        using var output = new FakeOutput
        {
            RowsWritten = () =>
            {
                written.Set();
                throw new IOException();
            }
        };

        await Assert.ThrowsAsync<IOException>(() => WriteAsync(output, 2, row => row < 1 ? "a" : written.Wait(Limit).ToString()));
    }

    [Fact]
    public async Task ResultIsClosedWhenReadingFails()
    {
        using var output = new FakeOutput();

        await Assert.ThrowsAsync<InvalidOperationException>(() => WriteAsync(output, 3, static row => row < 2 ? "a" : throw new InvalidOperationException()));

        Assert.Equal(["a", "a"], output.Values);
        Assert.Equal(new ResultSetEndEvent(0, 2, null), output.Events.Last());
    }

    private static async Task WriteAsync(FakeOutput output, int count, Func<int, string?> readRow)
    {
        using var table = new DataTable();
        table.Columns.Add("a", typeof(int));
        for (var i = 0; i < count; i++)
        {
            table.Rows.Add(i);
        }

        using var reader = table.CreateDataReader();
        var writer = new ExecutionWriter(output);
        await using var writerScope = writer.ConfigureAwait(true);
        await writer.WriteResultAsync(reader, Columns, _ => readRow(reader.GetInt32(0)), TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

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
