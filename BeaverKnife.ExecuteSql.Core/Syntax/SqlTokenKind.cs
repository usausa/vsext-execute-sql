namespace BeaverKnife.ExecuteSql.Core.Syntax;

public enum SqlTokenKind
{
    Word,
    Name,
    StringLiteral,
    Number,
    Variable,
    Operator,
    Semicolon,
    OpenParenthesis,
    CloseParenthesis
}
