namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

using TextRange = Microsoft.VisualStudio.RpcContracts.Utilities.Range;

public sealed class ActiveEditorTests
{
    private const string Context =
        """
        {
          "ActiveTextViewId": 3,
          "TextViews": {
            "0": { "Id": 0, "Document": { "Uri": "C:\\App\\other.sql", "Version": 1 }, "Selections": [] },
            "3": {
              "Id": 3,
              "Document": { "Uri": "C:\\a\u0026b #1%20\\query.sql", "Version": 7 },
              "Selections": [
                { "ActivePoint": { "Line": 1, "Column": 4 }, "AnchorPoint": { "Line": 2, "Column": 0 }, "InsertionPoint": { "Line": 1, "Column": 4 } },
                { "ActivePoint": { "Line": 5, "Column": 9 }, "AnchorPoint": { "Line": 5, "Column": 2 }, "InsertionPoint": { "Line": 5, "Column": 9 } }
              ]
            }
          },
          "TextDocuments": {}
        }
        """;

    [Fact]
    public void ActiveTextViewIsFound()
    {
        var editor = ActiveEditor.Parse(Context, null);

        Assert.NotNull(editor);
        Assert.Equal(@"C:\a&b #1%20\query.sql", editor.FilePath);
        Assert.Equal(7, editor.TextVersion);
        Assert.Equal([new TextRange(1, 4, 2, 0), new TextRange(5, 2, 5, 9)], editor.Ranges);
    }

    [Theory]
    [InlineData("file:///C:/a&b%20%231%2520/query.sql", @"C:\a&b #1%20\query.sql")]
    [InlineData(@"\\\\server\\share\\query.sql", @"\\server\share\query.sql")]
    [InlineData("query.sql", null)]
    [InlineData("untitled:query.sql", null)]
    public void DocumentIsFile(string moniker, string? expected)
    {
        var value = $$"""{ "ActiveTextViewId": 0, "TextViews": { "0": { "Document": { "Uri": "{{moniker}}", "Version": 1 }, "Selections": [] } } }""";

        Assert.Equal(expected, ActiveEditor.Parse(value, null)?.FilePath);
    }

    [Theory]
    [InlineData(1, 2, 1, 2, false)]
    [InlineData(1, 2, 1, 3, true)]
    [InlineData(1, 2, 2, 2, true)]
    public void SelectionIsNotEmpty(int startLine, int startColumn, int endLine, int endColumn, bool expected)
    {
        var range = new TextRange(startLine, startColumn, endLine, endColumn);

        Assert.Equal(expected, new ActiveEditor(string.Empty, 1, [range], null).HasSelection);
        Assert.True(new ActiveEditor(string.Empty, 1, [range, range], null).HasSelection);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("null", true)]
    [InlineData("\"\"", true)]
    [InlineData("\"C:\\\\App\\\\note.txt\"", true)]
    [InlineData("\"c:\\\\A\u0026B #1%20\\\\query.SQL\"", true)]
    [InlineData("\"C:\\\\App\\\\other.sql\"", false)]
    public void AnotherSqlIsNotSelected(string? selection, bool expected)
    {
        Assert.Equal(expected, ActiveEditor.Parse(Context, selection)?.IsSelected);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("""{ "ActiveTextViewId": -1, "TextViews": {} }""")]
    public void ActiveTextViewIsNotFound(string value)
    {
        Assert.Null(ActiveEditor.Parse(value, null));
    }
}
