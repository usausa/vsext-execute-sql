namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal sealed class PlanRetryRule
{
    private const int PermissionDenied = 262;

    private const string PlanPermission = "SHOWPLAN";

    private static readonly HashSet<string> PlannedKeywords = ["INSERT", "UPDATE", "DELETE", "MERGE", "INTO"];

    private readonly IReadOnlyList<ExecutionUnit> units;

    private readonly PlanMode mode;

    public PlanRetryRule(IReadOnlyList<ExecutionUnit> units, PlanMode mode)
    {
        this.units = units;
        this.mode = mode;
    }

    public bool CanRetry(ExecutionUnit unit, int number, string message, bool hasPlans) =>
        (mode == PlanMode.Actual) && !hasPlans && (number == PermissionDenied) && message.Contains(PlanPermission, StringComparison.Ordinal) &&
        units.TakeWhile(x => x != unit).Append(unit).Select(static x => BatchWords.Read(x).ToList()).All(static x => HasOnlyPlannedChanges(x) && !SwitchesPlan(x));

    private static bool HasOnlyPlannedChanges(List<string> words) => SqlServerChangeFinder.Find(words).All(static x => PlannedKeywords.Contains(x.Keyword));

    private static bool SwitchesPlan(List<string> words) => words.Contains("STATISTICS") && words.Contains("XML");
}
