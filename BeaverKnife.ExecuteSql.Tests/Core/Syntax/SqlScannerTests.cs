namespace BeaverKnife.ExecuteSql.Core.Syntax;

public sealed class SqlScannerTests
{
    [Theory]
    [InlineData("SELECT id_1, 名前$ FROM t", "Word SELECT", "Word id_1", "Operator ,", "Word 名前$", "Word FROM", "Word t")]
    [InlineData("(1 + 1.5e3);", "OpenParenthesis (", "Number 1", "Operator +", "Number 1.5e3", "CloseParenthesis )", "Semicolon ;")]
    [InlineData("a<>b", "Word a", "Operator <", "Operator >", "Word b")]
    [InlineData("'it''s; -- x' 'b'", "StringLiteral 'it''s; -- x'", "StringLiteral 'b'")]
    [InlineData("'a\\' b", "StringLiteral 'a\\'", "Word b")]
    [InlineData("\"a\"\";\" `b``;` [c;] [d]];]", "Name \"a\"\";\"", "Name `b``;`", "Name [c;]", "Name [d]];]")]
    [InlineData("? ?1 :a @b $c #d", "Variable ?", "Variable ?1", "Variable :a", "Variable @b", "Variable $c", "Variable #d")]
    [InlineData(": @ $ #", "Operator :", "Operator @", "Operator $", "Operator #")]
    [InlineData("a -- b; 'c\r\nd", "Word a", "Word d")]
    [InlineData("a -- b\rc\nd", "Word a", "Word d")]
    [InlineData("a /* b; ' \n /* */ c", "Word a", "Word c")]
    [InlineData("a /*/ b */ c", "Word a", "Word c")]
    [InlineData("a - b / c", "Word a", "Operator -", "Word b", "Operator /", "Word c")]
    [InlineData("\uFEFF\t\v\f a", "Word a")]
    [InlineData("a 'b;", "Word a", "StringLiteral 'b;")]
    [InlineData("a [b;", "Word a", "Name [b;")]
    [InlineData("a /* b;", "Word a")]
    [InlineData("a -- b;", "Word a")]
    [InlineData(" \r\n ")]
    public void TextIsSplitIntoTokens(string source, params string[] tokens)
    {
        Assert.Equal(tokens, SqlScanner.Scan(source).Select(x => $"{x.Kind} {source[x.Start..x.End]}"));
    }

    [Theory]
    [InlineData("a b\n c\r\n\r\nd\re", "a", "c", "d", "e")]
    [InlineData("a /* \n */ b\n/* x */ c d", "a", "c")]
    [InlineData("a -- x\nb", "a", "b")]
    [InlineData("  a", "a")]
    public void FirstTokenOfLineIsMarked(string source, params string[] tokens)
    {
        Assert.Equal(tokens, SqlScanner.Scan(source).Where(static x => x.IsLineStart).Select(x => source[x.Start..x.End]));
    }

    [Fact]
    public void WordIsComparedIgnoringCase()
    {
        const string source = "Create \"create\" creates";
        var tokens = SqlScanner.Scan(source).ToList();

        Assert.Equal([true, false, false], tokens.Select(static x => x.IsWord(source, "CREATE")));
    }
}
