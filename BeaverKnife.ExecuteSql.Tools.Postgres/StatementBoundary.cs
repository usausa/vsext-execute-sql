namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using BeaverKnife.ExecuteSql.Core.Syntax;

internal sealed class StatementBoundary
{
    private int position;

    private int parenthesisDepth;

    private int blockDepth;

    public bool IsEnd(string sql, IReadOnlyList<SqlToken> tokens)
    {
        var isRoutine = PostgresTokens.IsRoutine(sql, tokens);
        for (; position < tokens.Count; position++)
        {
            Read(sql, tokens[position], isRoutine);
        }

        if ((parenthesisDepth > 0) || (blockDepth > 0))
        {
            return false;
        }

        position = 0;
        return true;
    }

    private void Read(string sql, SqlToken token, bool isRoutine)
    {
        switch (token.Kind)
        {
            case SqlTokenKind.OpenParenthesis:
                parenthesisDepth++;
                break;
            case SqlTokenKind.CloseParenthesis when parenthesisDepth > 0:
                parenthesisDepth--;
                break;
            case SqlTokenKind.Word when isRoutine && (parenthesisDepth == 0):
                ReadBlock(sql, token);
                break;
        }
    }

    private void ReadBlock(string sql, SqlToken token)
    {
        if (token.IsWord(sql, "BEGIN") || ((blockDepth > 0) && token.IsWord(sql, "CASE")))
        {
            blockDepth++;
        }
        else if ((blockDepth > 0) && token.IsWord(sql, "END"))
        {
            blockDepth--;
        }
    }
}
