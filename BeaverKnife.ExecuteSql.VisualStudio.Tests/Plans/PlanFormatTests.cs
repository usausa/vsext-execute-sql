namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

public sealed class PlanFormatTests
{
    [Theory]
    [InlineData(null, "")]
    [InlineData(1.0, "1")]
    [InlineData(1.049, "1")]
    [InlineData(1.05, "↑ 1.1")]
    [InlineData(9.94, "↑ 9.9")]
    [InlineData(1234.0, "↑ 1,234")]
    [InlineData(0.951, "1")]
    [InlineData(0.5, "↓ 2")]
    [InlineData(0.001, "↓ 1,000")]
    public void FactorIsFormatted(double? value, string expected)
    {
        Assert.Equal(expected, PlanFormat.FormatFactor(value));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData(0.0, "0")]
    [InlineData(0.333, "0.33")]
    [InlineData(1234.4, "1,234")]
    public void NumberIsFormatted(double? value, string expected)
    {
        Assert.Equal(expected, PlanFormat.FormatNumber(value));
    }

    [Theory]
    [InlineData(999_999, "999,999")]
    [InlineData(1_000_000, "1M")]
    [InlineData(1_250_000_000, "1,250M")]
    public void LargeNumberIsShortened(double value, string expected)
    {
        Assert.Equal(expected, PlanFormat.FormatShortNumber(value));
    }

    [Theory]
    [InlineData(null, "", "", "")]
    [InlineData(0.026, "0.03", "0.026", "0.0%")]
    [InlineData(1234.56, "1,234.56", "1,235", "1234.6%")]
    public void ValuesAreFormatted(double? value, string time, string cost, string percentage)
    {
        Assert.Equal((time, cost, percentage), (PlanFormat.FormatTime(value), PlanFormat.FormatCost(value), PlanFormat.FormatPercentage(value)));
    }
}
