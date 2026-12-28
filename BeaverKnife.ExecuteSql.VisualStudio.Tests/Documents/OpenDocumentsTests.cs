namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

public sealed class OpenDocumentsTests
{
    private const string FilePath = @"C:\App\query.sql";

    private readonly FakeDocumentService service = new();

    private readonly OpenDocuments documents;

    public OpenDocumentsTests()
    {
        documents = new OpenDocuments(service);
        service.Edit("a");
    }

    [Fact]
    public async Task CopyIsReused()
    {
        Assert.Equal("a", await ReadAsync(false));
        service.Edit("b");

        Assert.Equal("ab", await ReadAsync(false));
        Assert.Equal(1, service.CopyCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EditDuringFirstReadIsNotLost(bool isExact)
    {
        service.EditsAfterCopy.Enqueue("b");

        Assert.Equal("a", await ReadAsync(isExact));
        service.Edit("c");

        Assert.Equal("abc", await ReadAsync(isExact));
        service.Edit("d");

        Assert.Equal("abcd", await ReadAsync(isExact));
        Assert.Equal(2, service.CopyCount);
    }

    [Fact]
    public async Task CurrentTextIsReadWhenVersionIsGone()
    {
        service.EditsBeforeCopy.Enqueue("b");

        Assert.Equal("ab", await ReadAsync(false));
    }

    [Fact]
    public async Task SelectionIsNotAppliedToAnotherVersion()
    {
        service.EditsBeforeCopy.Enqueue("b");

        Assert.Null(await ReadAsync(true));
    }

    [Fact]
    public async Task CopyOfOthersIsNotUsed()
    {
        var path = new DocumentCopy(FilePath).Path;
        service.EditsAfterCopy.Enqueue("b");
        await service.RequestAsync(path, service.Version);
        service.Edit("c");
        service.Edit("d");

        Assert.Equal("abcd", await ReadAsync(false));
    }

    [Fact]
    public async Task ClosedCopyIsNotUsed()
    {
        await ReadAsync(false);
        documents.Closed(FilePath);
        await ReadAsync(false);

        Assert.Equal(2, service.CopyCount);
    }

    private async Task<string?> ReadAsync(bool isExact)
    {
        var document = await documents.ReadAsync(FilePath, service.Version, isExact).ConfigureAwait(true);
        return document?.Text;
    }
}
