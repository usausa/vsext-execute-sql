namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

using TextRange = Microsoft.VisualStudio.RpcContracts.Utilities.Range;

public sealed class DocumentTextTests
{
    [Theory]
    [InlineData(0, 7, 0, 9, "1;")]
    [InlineData(0, 7, 1, 8, "1;\r\nSELECT 2")]
    [InlineData(1, 0, 2, 0, "SELECT 2;\r\n")]
    [InlineData(2, 0, 2, 0, "")]
    public void SpanIsRangeOfLines(int startLine, int startColumn, int endLine, int endColumn, string expected)
    {
        var document = new DocumentText(@"C:\App\query.sql", "SELECT 1;\r\nSELECT 2;\r\n", [0, 11, 22]);

        var (offset, length) = document.GetSpan(new TextRange(startLine, startColumn, endLine, endColumn));

        Assert.Equal(expected, document.Text.Substring(offset, length));
    }
}
