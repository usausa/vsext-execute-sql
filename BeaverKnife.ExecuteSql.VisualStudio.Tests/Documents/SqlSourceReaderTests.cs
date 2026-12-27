namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

public sealed class SqlSourceReaderTests
{
    private const string FilePath = @"C:\App\query.sql";

    private const string Text = "SELECT 1;\r\n  SELECT 2;\r\n";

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
    public void DocumentIsNeeded()
    {
        var source = SqlSourceReader.Read(null, out var error);

        Assert.Null(source);
        Assert.Equal("Open a '.sql' file to execute.", error);
    }
}
