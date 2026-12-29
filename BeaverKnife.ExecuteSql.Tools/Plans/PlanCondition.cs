namespace BeaverKnife.ExecuteSql.Tools.Plans;

using BeaverKnife.ExecuteSql.Core.Syntax;

public static class PlanCondition
{
    public static string TrimParentheses(string text, SqlSyntax syntax)
    {
        var depth = 0;
        foreach (var token in SqlScanner.Scan(text, syntax))
        {
            depth += token.Kind switch
            {
                SqlTokenKind.OpenParenthesis => 1,
                SqlTokenKind.CloseParenthesis => -1,
                _ => 0
            };
            if (depth == 0)
            {
                return (token.Kind == SqlTokenKind.CloseParenthesis) && (token.End == text.Length) ? text[1..^1] : text;
            }
        }

        return text;
    }
}
