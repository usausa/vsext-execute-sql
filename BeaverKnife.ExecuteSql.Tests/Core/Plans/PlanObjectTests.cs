namespace BeaverKnife.ExecuteSql.Core.Plans;

public sealed class PlanObjectTests
{
    [Theory]
    [InlineData("t", null, null, "t")]
    [InlineData("t", "i", null, "t.i")]
    [InlineData("t", "i", "a", "t.i a")]
    [InlineData("t", null, "t", "t")]
    [InlineData(null, "i", null, "i")]
    public void NameIsFormatted(string? table, string? index, string? alias, string expected)
    {
        Assert.Equal(expected, new PlanObject { Schema = "s", Table = table, Index = index, Alias = alias }.FormatName());
    }
}
