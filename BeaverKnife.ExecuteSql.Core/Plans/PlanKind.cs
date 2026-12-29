namespace BeaverKnife.ExecuteSql.Core.Plans;

public enum PlanKind
{
    Other,
    TableScan,
    IndexScan,
    IndexSeek,
    Lookup,
    Join,
    Aggregate,
    Sort,
    Limit,
    Filter,
    Compute,
    Union,
    Materialize,
    Exchange,
    Modify,
    Function,
    Constant
}
