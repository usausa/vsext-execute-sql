namespace BeaverKnife.ExecuteSql.Core.Syntax;

public readonly record struct SqlToken(SqlTokenKind Kind, int Start, int End)
{
    public bool IsLineStart { get; init; }

    public bool IsCommentMark => (Kind == SqlTokenKind.Operator) && (End - Start > 1);

    public bool IsWord(string source, string word) =>
        source.AsSpan(Start, End - Start).Equals(word, StringComparison.OrdinalIgnoreCase);
}
