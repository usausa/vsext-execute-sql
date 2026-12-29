namespace BeaverKnife.ExecuteSql.Tools.MySql;

using System.Text.RegularExpressions;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal static partial class MySqlExplain
{
    public const string JsonPrefix = "EXPLAIN FORMAT=JSON ";

    private const string EstimatedPrefix = "EXPLAIN FORMAT=TREE ";

    private const string ActualPrefix = "EXPLAIN ANALYZE FORMAT=TREE ";

    private static readonly HashSet<string> ChangeKeywords = ["INSERT", "REPLACE", "UPDATE", "DELETE"];

    private static readonly HashSet<string> ReadKeywords = ["SELECT", "VALUES", "TABLE"];

    [GeneratedRegex("@@(?:(?:session|local)\\.)?`?(?:warning|error)_count", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DiagnosticCount { get; }

    public static string? FindPrefix(ExecutionUnit unit, IReadOnlyList<SqlToken> tokens, PlanMode mode)
    {
        if (!ChangeKeywords.Contains(unit.Keyword) && !ReadKeywords.Contains(unit.Keyword))
        {
            return null;
        }

        return mode switch
        {
            PlanMode.Estimated => EstimatedPrefix,
            PlanMode.Actual when !ReadsPreviousResult(unit.Text, tokens) => ActualPrefix,
            _ => null
        };
    }

    private static bool ReadsPreviousResult(string text, IReadOnlyList<SqlToken> tokens) =>
        DiagnosticCount.IsMatch(text) ||
        tokens.Zip(tokens.Skip(1)).Any(x => (x.First.IsWord(text, "ROW_COUNT") || x.First.IsWord(text, "FOUND_ROWS")) && (x.Second.Kind == SqlTokenKind.OpenParenthesis));

    public static bool ChangesSession(ExecutionUnit unit) => (unit.Keyword is "USE" or "SET") && (MySqlChangeFinder.Find(unit).Count == 0);

    public static bool CanRepeat(ExecutionUnit unit, IReadOnlyList<SqlToken> tokens) => ChangesSession(unit) && !tokens.Any(static x => x.Kind == SqlTokenKind.OpenParenthesis);

    public static bool MustExecute(ExecutionUnit unit, IReadOnlyList<SqlToken> tokens)
    {
        return ChangeKeywords.Contains(unit.Keyword) || Enumerable.Range(0, tokens.Count).Any(x => IsWord(x, "INTO") || IsLock(x));

        bool IsLock(int index) => (IsWord(index, "FOR") && (IsWord(index + 1, "UPDATE") || IsWord(index + 1, "SHARE"))) || (IsWord(index, "LOCK") && IsWord(index + 1, "IN"));

        bool IsWord(int index, string word) => MySqlTokens.IsWord(unit.Text, tokens, index, word);
    }
}
