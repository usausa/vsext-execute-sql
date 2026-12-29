namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;

internal static class PlanSamples
{
    public static PlanOperator CreateOperator(string name, params PlanOperator[] children) => new(0, PlanKind.Join, name) { Children = children };

    public static PlanStatement CreateStatement(string text = "SELECT 1", PlanOperator? root = null) => new(text, "SELECT", root ?? CreateOperator("a", CreateOperator("b"), CreateOperator("c")));

    public static PlanEvent CreateEvent(PlanStatement? statement = null, PlanMode mode = PlanMode.Actual) => new(mode, "postgres-json", "[]", statement ?? CreateStatement());

    public static PlanNode CreateNode(PlanOperator value) => new(value, new PlanScale(value), static _ => { });
}
