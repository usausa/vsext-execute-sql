namespace BeaverKnife.ExecuteSql.Core.Syntax;

[Flags]
public enum SqlCharKinds
{
    None = 0,
    Space = 1,
    NameQuote = 2,
    VariablePrefix = 4,
    Name = 8,
    NamePart = 16,
    Digit = 32,
    Prefix = 64,
    CommentMark = 128
}
