namespace BeaverKnife.ExecuteSql.Core.Syntax;

public sealed class TextPositionTests
{
    [Theory]
    [InlineData("abc", 0, 1, 1)]
    [InlineData("abc", 3, 1, 4)]
    [InlineData("a\nb", 1, 1, 2)]
    [InlineData("a\nb", 2, 2, 1)]
    [InlineData("a\r\nb", 2, 2, 1)]
    [InlineData("a\r\nb", 3, 2, 1)]
    [InlineData("a\rb", 2, 2, 1)]
    [InlineData("a\n\r\n\rb", 5, 4, 1)]
    [InlineData("日本\n語😀x", 6, 2, 4)]
    public void OffsetIsConvertedToLineAndColumn(string source, int offset, int line, int column)
    {
        Assert.Equal((line, column), TextPosition.ToLineColumn(source, offset));
    }
}
