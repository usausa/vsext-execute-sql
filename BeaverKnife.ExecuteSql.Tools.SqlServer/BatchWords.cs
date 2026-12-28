namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal static class BatchWords
{
    public static IEnumerable<string> Read(ExecutionUnit unit)
    {
        var text = unit.Text;
        return SqlScanner.Scan(text, SqlSyntax.SqlServer).Select(x => GetWord(text, x));
    }

    private static string GetWord(string text, SqlToken token) =>
        token.Kind == SqlTokenKind.StringLiteral ? "'" : text[token.Start..token.End].ToUpperInvariant();
}
