namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

using TextRange = Microsoft.VisualStudio.RpcContracts.Utilities.Range;

public sealed class SqlSourceReaderTests
{
    private const string FilePath = @"C:\App\query.sql";

    private const string OtherPath = @"C:\App\other.sql";

    private const string Text = "SELECT 1;\r\n  SELECT 2;\r\n";

    private readonly FakeDocumentService service = new();

    private readonly FakeClientContext context = new();

    public SqlSourceReaderTests()
    {
        service.Edit(Text);
    }

    [Fact]
    public void WholeTextIsReadWithoutSelection()
    {
        var source = SqlSourceReader.Read(FilePath, Text, [(3, 0)], out var error);

        Assert.Null(error);
        Assert.Equal(Text, source?.Text);
        Assert.Equal(new FileLocation(FilePath, 2, 5), source?.GetLocation(2, 5));
    }

    [Theory]
    [InlineData("SELECT 2;", 1, 1, 2, 3)]
    [InlineData("SELECT 2;", 1, 8, 2, 10)]
    [InlineData("1;\r\n  SELECT 2;", 1, 1, 1, 8)]
    [InlineData("1;\r\n  SELECT 2;", 2, 3, 2, 3)]
    public void LocationOfSelectionIsPositionInFile(string selection, int line, int column, int expectedLine, int expectedColumn)
    {
        var source = SqlSourceReader.Read(FilePath, Text, [(Text.IndexOf(selection, StringComparison.Ordinal), selection.Length)], out _);

        Assert.Equal(selection, source?.Text);
        Assert.Equal(new FileLocation(FilePath, expectedLine, expectedColumn), source?.GetLocation(line, column));
    }

    [Fact]
    public void BlankSelectionIsNotExecuted()
    {
        var source = SqlSourceReader.Read(FilePath, Text, [(9, 4)], out var error);

        Assert.Null(source);
        Assert.Equal("The selection has only white space. Clear the selection to execute the whole file.", error);
    }

    [Fact]
    public void SelectionsAreNotExecuted()
    {
        var source = SqlSourceReader.Read(FilePath, Text, [(0, 9), (13, 9)], out var error);

        Assert.Null(source);
        Assert.Equal("There are two or more selections. Select one range, or clear the selection to execute the whole file.", error);
    }

    [Fact]
    public async Task SelectionOfActiveEditorIsRead()
    {
        context.SetEditor(FilePath, service.Version, new TextRange(1, 2, 1, 11));
        context.SetSelection(FilePath);

        var (source, error) = await ReadAsync();

        Assert.Null(error);
        Assert.Equal("SELECT 2;", source?.Text);
        Assert.Equal(new FileLocation(FilePath, 2, 3), source?.GetLocation(1, 1));
    }

    [Fact]
    public async Task CaretIsNotUsedInAnotherVersion()
    {
        context.SetEditor(FilePath, service.Version - 1, new TextRange(9, 9, 9, 9));

        var (source, error) = await ReadAsync();

        Assert.Null(error);
        Assert.Equal(Text, source?.Text);
    }

    [Fact]
    public async Task SelectionIsNotUsedInAnotherVersion()
    {
        context.SetEditor(FilePath, service.Version - 1, new TextRange(1, 2, 1, 11));

        var (source, error) = await ReadAsync();

        Assert.Null(source);
        Assert.Equal("The text of 'query.sql' could not be read. Execute it again.", error);
    }

    [Fact]
    public async Task RenamedFileIsNotExecuted()
    {
        context.SetEditor(FilePath, service.Version, new TextRange(0, 0, 0, 0));
        service.IsOpen = false;

        var (source, error) = await ReadAsync();

        Assert.Null(source);
        Assert.Equal("'query.sql' was renamed. Close the file and open it again to execute it.", error);
    }

    [Fact]
    public async Task HiddenFileIsNotExecuted()
    {
        context.SetEditor(FilePath, service.Version, new TextRange(0, 0, 0, 0));
        context.SetSelection(OtherPath);

        var (source, error) = await ReadAsync();

        Assert.Null(source);
        Assert.Equal("'other.sql' is selected, but the active editor is 'query.sql'. Click the SQL and execute it again. If 'other.sql' was renamed, close it and open it again.", error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(@"C:\App\note.txt")]
    public async Task SqlFileIsNeeded(string? path)
    {
        if (path is not null)
        {
            context.SetEditor(path, service.Version, new TextRange(0, 0, 0, 0));
        }

        var (source, error) = await ReadAsync();

        Assert.Null(source);
        Assert.Equal("Open a '.sql' file to execute.", error);
    }

    private Task<(SqlSource? Source, string? Error)> ReadAsync() =>
        SqlSourceReader.ReadAsync(new OpenDocuments(service), context);
}
