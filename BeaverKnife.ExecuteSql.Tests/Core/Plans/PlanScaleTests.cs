namespace BeaverKnife.ExecuteSql.Core.Plans;

public sealed class PlanScaleTests
{
    [Fact]
    public void TimeIsUsedFirst()
    {
        var root = Create(1, 30, Create(3, 10), Create(null, null));
        var scale = new PlanScale(root);

        Assert.True(scale.IsTime);
        Assert.False(scale.IsEmpty);
        Assert.Equal([25, 75, null], root.Enumerate().Select(scale.GetPercentage));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    public void CostIsUsedWithoutTime(double? time)
    {
        var root = Create(time, 30, Create(time, 10));
        var scale = new PlanScale(root);

        Assert.False(scale.IsTime);
        Assert.False(scale.IsEmpty);
        Assert.Equal([75, 25], root.Enumerate().Select(scale.GetPercentage));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(0.0, 0.0)]
    public void ScaleCanBeEmpty(double? time, double? cost)
    {
        var root = Create(time, cost);
        var scale = new PlanScale(root);

        Assert.True(scale.IsEmpty);
        Assert.Null(scale.GetPercentage(root));
    }

    private static PlanOperator Create(double? time, double? cost, params PlanOperator[] children) =>
        new(0, PlanKind.Other, "a") { SelfMs = time, SelfCost = cost, Children = children };
}
