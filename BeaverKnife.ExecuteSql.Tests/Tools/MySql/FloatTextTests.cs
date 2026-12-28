namespace BeaverKnife.ExecuteSql.Tools.MySql;

public sealed class FloatTextTests
{
    [Theory]
    [InlineData(0d, "0")]
    [InlineData(-0d, "-0")]
    [InlineData(1d, "1")]
    [InlineData(-1.5, "-1.5")]
    [InlineData(120d, "120")]
    [InlineData(0.30000000000000004, "0.30000000000000004")]
    [InlineData(1e14, "100000000000000")]
    [InlineData(1.5e15, "1.5e15")]
    [InlineData(1234567890123456d, "1.234567890123456e15")]
    [InlineData(-1576263544702505.2, "-1576263544702505.2")]
    [InlineData(1e100, "1e100")]
    [InlineData(-1.7976931348623157E+308, "-1.7976931348623157e308")]
    [InlineData(1e-5, "0.00001")]
    [InlineData(-1.25e-15, "-0.00000000000000125")]
    [InlineData(1.2345678901234568e-15, "0.0000000000000012345678901234568")]
    [InlineData(1e-16, "1e-16")]
    [InlineData(5e-324, "5e-324")]
    public void DoubleIsWrittenAsServerDoes(double value, string text)
    {
        Assert.Equal(text, FloatText.Format(value));
    }

    [Theory]
    [InlineData(0.1f, "0.1")]
    [InlineData(1e7f, "10000000")]
    [InlineData(1.67772e7f, "16777200")]
    [InlineData(-3.40282e38f, "-3.40282e38")]
    [InlineData(1e-10f, "0.0000000001")]
    public void SingleIsWrittenAsServerDoes(float value, string text)
    {
        Assert.Equal(text, FloatText.Format(value));
    }

    [Theory]
    [InlineData(0d, 2, "0.00")]
    [InlineData(1.5, 2, "1.50")]
    [InlineData(1.5, 1, "1.5")]
    [InlineData(1.10000002384185791, 2, "1.10")]
    [InlineData(12d, 0, "12")]
    [InlineData(1e-7, 7, "0.0000001")]
    [InlineData(-3.7394e22, 1, "-37394000000000000000000.0")]
    [InlineData(-4771437734602.739, 5, "-4771437734602.73900")]
    public void DigitsAfterPointAreFixed(double value, int scale, string text)
    {
        Assert.Equal(text, FloatText.Format(value, scale));
    }
}
