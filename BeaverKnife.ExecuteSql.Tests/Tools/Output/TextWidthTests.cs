namespace BeaverKnife.ExecuteSql.Tools.Output;

using System.Text;

public sealed class TextWidthTests
{
    [Theory]
    [InlineData("", 0)]
    [InlineData("abc ~", 5)]
    [InlineData("é", 1)]
    [InlineData("e\u0301", 1)]
    [InlineData("日本", 4)]
    [InlineData("ｱｲｳ", 3)]
    [InlineData("ＡＢ１", 6)]
    [InlineData("ガ", 2)]
    [InlineData("か\u3099", 2)]
    [InlineData("1\u20DD", 1)]
    [InlineData("①…→", 3)]
    [InlineData("─│", 2)]
    [InlineData("😀𠮟", 4)]
    [InlineData("한국", 4)]
    [InlineData("a\u200Bb\u00ADc\uFEFF", 3)]
    public void WidthIsMeasured(string text, int expected)
    {
        Assert.Equal(expected, TextWidth.Measure(text));
    }

    [Fact]
    public void WideCharactersAreCounted()
    {
        Assert.Equal(182869, Enumerable.Range(0, 0x110000).Count(static x => Rune.IsValid(x) && (TextWidth.Measure(new Rune(x)) == 2)));
    }

    [Theory]
    [InlineData(0x1100, 0x115F)]
    [InlineData(0x2FF0, 0x3029)]
    [InlineData(0x3041, 0x3096)]
    [InlineData(0x3105, 0x312F)]
    [InlineData(0xAC00, 0xD7A3)]
    [InlineData(0xFF01, 0xFF60)]
    [InlineData(0xFFE0, 0xFFE6)]
    [InlineData(0x30000, 0x3FFFD)]
    public void WideCharactersAreInRange(int first, int last)
    {
        Assert.NotEqual(2, TextWidth.Measure(new Rune(first - 1)));
        Assert.Equal(2, TextWidth.Measure(new Rune(first)));
        Assert.Equal(2, TextWidth.Measure(new Rune(last)));
        Assert.NotEqual(2, TextWidth.Measure(new Rune(last + 1)));
    }
}
