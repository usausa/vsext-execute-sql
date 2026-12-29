namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using BeaverKnife.ExecuteSql.Core.Plans;

public sealed class PlanAppearanceTests
{
    [Fact]
    public void EveryKindHasIcon()
    {
        var icons = Enum.GetValues<PlanKind>().Select(PlanAppearance.GetIcon).ToList();

        Assert.Equal(icons.Count, icons.Distinct().Count());
        Assert.All(icons, static x => Assert.StartsWith("KnownMonikers.", x, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(PlanKind.TableScan, false, "Read")]
    [InlineData(PlanKind.TableScan, true, "Scan")]
    [InlineData(PlanKind.IndexScan, true, "Read")]
    [InlineData(PlanKind.IndexSeek, true, "Seek")]
    [InlineData(PlanKind.Union, false, "Join")]
    [InlineData(PlanKind.Materialize, false, "Sort")]
    [InlineData(PlanKind.Modify, false, "Modify")]
    [InlineData(PlanKind.Exchange, false, "Other")]
    public void KindHasGroup(PlanKind kind, bool isScaleEmpty, string expected)
    {
        Assert.Equal(expected, PlanAppearance.GetGroup(kind, isScaleEmpty));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData(9.9, "")]
    [InlineData(10.0, "Low")]
    [InlineData(40.0, "Middle")]
    [InlineData(90.0, "High")]
    public void HeatHasLevels(double? percentage, string expected)
    {
        Assert.Equal(expected, PlanAppearance.GetHeat(percentage));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData(1.0, "")]
    [InlineData(9.9, "")]
    [InlineData(10.0, "Low")]
    [InlineData(100.0, "Middle")]
    [InlineData(1000.0, "High")]
    [InlineData(0.1, "Low")]
    [InlineData(0.01, "Middle")]
    [InlineData(0.001, "High")]
    public void MismatchHasLevels(double? factor, string expected)
    {
        Assert.Equal(expected, PlanAppearance.GetMismatch(factor));
    }
}
