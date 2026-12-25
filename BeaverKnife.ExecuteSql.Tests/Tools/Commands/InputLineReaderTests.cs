namespace BeaverKnife.ExecuteSql.Tools.Commands;

public sealed class InputLineReaderTests
{
    private readonly RequestInput input = new();

    [Fact]
    public async Task LinesAreReadBeforeInputIsClosed()
    {
        var reader = new InputLineReader(input.Open());

        await input.WriteAsync("a\r\n\n日本😀\nb");

        Assert.Equal("a", await reader.ReadLineAsync(TestContext.Current.CancellationToken));
        Assert.Equal(string.Empty, await reader.ReadLineAsync(TestContext.Current.CancellationToken));
        Assert.Equal("日本😀", await reader.ReadLineAsync(TestContext.Current.CancellationToken));
        Assert.False(reader.Completion.IsCompleted);

        input.Close();

        Assert.Equal("b", await reader.ReadLineAsync(TestContext.Current.CancellationToken));
        Assert.Null(await reader.ReadLineAsync(TestContext.Current.CancellationToken));
        Assert.True(reader.Completion.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task FailureIsThrownAfterLines()
    {
        var reader = new InputLineReader(input.Open());

        await input.WriteAsync("a\n");

        Assert.Equal("a", await reader.ReadLineAsync(TestContext.Current.CancellationToken));

        input.Close(new IOException());

        await Assert.ThrowsAsync<IOException>(() => reader.ReadLineAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ReadingIsCanceled()
    {
        using var source = new CancellationTokenSource();
        var reading = new InputLineReader(input.Open()).ReadLineAsync(source.Token);

        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reading);
    }
}
