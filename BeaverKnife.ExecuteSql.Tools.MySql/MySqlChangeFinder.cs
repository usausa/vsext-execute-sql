namespace BeaverKnife.ExecuteSql.Tools.MySql;

using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal static class MySqlChangeFinder
{
    public static IReadOnlyList<StatementChange> Find(ExecutionUnit unit)
    {
        var text = unit.Text;
        var changes = new List<StatementChange>();
        var tokens = new List<SqlToken>();
        var boundary = new RoutineBoundary();
        foreach (var token in SqlScanner.Scan(text, SqlSyntax.MySql))
        {
            tokens.Add(token);
            if ((token.Kind == SqlTokenKind.Semicolon) && boundary.IsEnd(text, tokens))
            {
                AddChanges(changes, text, tokens);
                tokens.Clear();
            }
        }

        if (boundary.IsEnd(text, tokens))
        {
            AddChanges(changes, text, tokens);
        }
        else
        {
            AddParts(changes, text, tokens);
        }

        return changes;
    }

    private static void AddParts(List<StatementChange> changes, string text, List<SqlToken> tokens)
    {
        var start = 0;
        for (var i = 0; i < tokens.Count; i++)
        {
            if ((tokens[i].Kind == SqlTokenKind.Semicolon) || (i == tokens.Count - 1))
            {
                AddChanges(changes, text, tokens[start..(i + 1)]);
                start = i + 1;
            }
        }
    }

    private static void AddChanges(List<StatementChange> changes, string text, IEnumerable<SqlToken> tokens) => changes.AddRange(new MySqlStatement(text, tokens).FindChanges());
}
