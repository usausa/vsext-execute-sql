namespace BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class CellValueTests
{
    [Theory]
    [InlineData("", 0, "", 0, false)]
    [InlineData("abc", 3, "abc", 3, false)]
    [InlineData("abc", 2, "ab", 3, true)]
    [InlineData("a😀b", 2, "a", 4, true)]
    [InlineData("a😀b", 3, "a😀", 4, true)]
    [InlineData("😀", 1, "", 2, true)]
    [InlineData("a", 0, "", 1, true)]
    public void TextIsCutBetweenCharacters(string text, int maxLength, string expected, long length, bool isCut)
    {
        var value = CellValue.FromText(text, maxLength);

        Assert.Equal((expected, length, isCut), (value.Text, value.Length, value.IsCut));
    }

    [Theory]
    [InlineData(new byte[0], 10, "0x", 2, false)]
    [InlineData(new byte[] { 0, 255 }, 6, "0x00FF", 6, false)]
    [InlineData(new byte[] { 0, 255 }, 5, "0x00F", 6, true)]
    [InlineData(new byte[] { 0, 255 }, 1, "0", 6, true)]
    public void BytesAreHexadecimal(byte[] bytes, int maxLength, string expected, long length, bool isCut)
    {
        var value = CellValue.FromBytes(bytes, maxLength);

        Assert.Equal((expected, length, isCut), (value.Text, value.Length, value.IsCut));
    }
}
