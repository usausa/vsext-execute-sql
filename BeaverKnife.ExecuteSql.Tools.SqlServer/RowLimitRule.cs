namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using BeaverKnife.ExecuteSql.Tools.Execution;

internal sealed class RowLimitRule
{
    private static readonly HashSet<string> SessionKeywords =
    [
        "TRAN", "IMPLICIT_TRANSACTIONS", "ANSI_DEFAULTS", "EXEC", "EXECUTE", "STATISTICS", "ROWCOUNT_BIG"
    ];

    private static readonly HashSet<string> OtherKeywords = ["REVERT", "SETUSER", "READTEXT"];

    private readonly IReadOnlyList<ExecutionUnit> units;

    private readonly Lazy<bool> isIndependent;

    public RowLimitRule(IReadOnlyList<ExecutionUnit> units)
    {
        this.units = units;
        isIndependent = new Lazy<bool>(IsIndependent);
    }

    public bool CanStop(ExecutionUnit unit) => isIndependent.Value && IsSingleSelect(BatchWords.Read(unit).ToList());

    private bool IsIndependent() => !units.Select(static x => BatchWords.Read(x).ToList()).Any(static x => HasSessionKeyword(x) || CallsProcedure(x));

    private static bool HasSessionKeyword(List<string> words) => words.Where((_, i) => IsSessionKeyword(words, i)).Any();

    private static bool IsSessionKeyword(List<string> words, int index) => words[index] switch
    {
        "TRANSACTION" => (index == 0) || (words[index - 1] != "SET"),
        "@ROWCOUNT" or "@ERROR" => words[index - 1] == "@",
        var word => SessionKeywords.Contains(word)
    };

    private static bool CallsProcedure(List<string> words) => SqlServerChangeFinder.Find(words).Any(static x => SqlServerChangeFinder.IsUnknown(x.Keyword));

    private static bool IsSingleSelect(List<string> words)
    {
        if (SqlServerChangeFinder.Find(words).Count > 0)
        {
            return false;
        }

        var depth = 0;
        var hasSelect = false;
        for (var i = 0; i < words.Count; i++)
        {
            switch (words[i])
            {
                case "(":
                    depth++;
                    break;
                case ")":
                    depth--;
                    break;
                case "SELECT" when depth == 0:
                    if (hasSelect && (words[i - 1] is not ("UNION" or "ALL" or "EXCEPT" or "INTERSECT")))
                    {
                        return false;
                    }

                    hasSelect = true;
                    break;
                case var word when (depth == 0) && IsStatement(word) && !(hasSelect ? IsPartOfSelect(words, i) : IsBeforeSelect(word)):
                    return false;
            }
        }

        return hasSelect;
    }

    private static bool IsStatement(string word) => SqlServerChangeFinder.ReadKeywords.Contains(word) || OtherKeywords.Contains(word);

    private static bool IsPartOfSelect(List<string> words, int index) => words[index] switch
    {
        "WITH" or "ELSE" or "END" => true,
        "FETCH" => (words[index - 1] is "ROW" or "ROWS") && (index + 2 < words.Count) && (words[index + 1] is "FIRST" or "NEXT") && (words[index + 2] != "FROM"),
        _ => false
    };

    private static bool IsBeforeSelect(string word) => word is "DECLARE" or "SET" or "WITH" or "ELSE" or "END";
}
