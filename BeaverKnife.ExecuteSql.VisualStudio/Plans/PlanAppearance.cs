namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using BeaverKnife.ExecuteSql.Core.Plans;

internal static class PlanAppearance
{
    public static string GetIcon(PlanKind kind) => kind switch
    {
        PlanKind.TableScan => "KnownMonikers.Table",
        PlanKind.IndexScan => "KnownMonikers.ClusteredIndex",
        PlanKind.IndexSeek => "KnownMonikers.FindNext",
        PlanKind.Lookup => "KnownMonikers.LookupList",
        PlanKind.Join => "KnownMonikers.Join",
        PlanKind.Aggregate => "KnownMonikers.AutoSum",
        PlanKind.Sort => "KnownMonikers.SortAscending",
        PlanKind.Limit => "KnownMonikers.GoToTop",
        PlanKind.Filter => "KnownMonikers.Filter",
        PlanKind.Compute => "KnownMonikers.Calculator",
        PlanKind.Union => "KnownMonikers.Union",
        PlanKind.Materialize => "KnownMonikers.Memory",
        PlanKind.Exchange => "KnownMonikers.ParallelExecution",
        PlanKind.Modify => "KnownMonikers.Edit",
        PlanKind.Function => "KnownMonikers.TableFunction",
        PlanKind.Constant => "KnownMonikers.Constant",
        _ => "KnownMonikers.QuestionMark"
    };

    public static string GetGroup(PlanKind kind, bool isScaleEmpty) => kind switch
    {
        PlanKind.TableScan when isScaleEmpty => "Scan",
        PlanKind.TableScan or PlanKind.IndexScan or PlanKind.Lookup => "Read",
        PlanKind.IndexSeek => "Seek",
        PlanKind.Join or PlanKind.Union => "Join",
        PlanKind.Aggregate or PlanKind.Sort or PlanKind.Materialize => "Sort",
        PlanKind.Modify => "Modify",
        _ => "Other"
    };

    public static string GetHeat(double? percentage) => percentage switch
    {
        >= 90 => "High",
        >= 40 => "Middle",
        >= 10 => "Low",
        _ => string.Empty
    };

    public static string GetMismatch(double? factor) => (factor < 1 ? 1 / factor : factor) switch
    {
        >= 1000 => "High",
        >= 100 => "Middle",
        >= 10 => "Low",
        _ => string.Empty
    };
}
