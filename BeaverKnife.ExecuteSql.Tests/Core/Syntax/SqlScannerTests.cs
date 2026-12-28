namespace BeaverKnife.ExecuteSql.Core.Syntax;

public sealed class SqlScannerTests
{
    [Theory]
    [InlineData("SELECT id_1, 名前$ FROM t", "Word SELECT", "Word id_1", "Operator ,", "Word 名前$", "Word FROM", "Word t")]
    [InlineData("(1 + 1.5e3);", "OpenParenthesis (", "Number 1", "Operator +", "Number 1.5e3", "CloseParenthesis )", "Semicolon ;")]
    [InlineData("1DELETE 1.DELETE 1.5.x 2e+3x 1ex 1e+ 0x1Fg", "Number 1", "Word DELETE", "Number 1.", "Word DELETE", "Number 1.5", "Operator .", "Word x", "Number 2e+3", "Word x", "Number 1e", "Word x", "Number 1e+", "Number 0x1F", "Word g")]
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
        Assert.Equal(tokens, SqlScanner.Scan(source, SqlSyntax.Sqlite).Select(x => $"{x.Kind} {source[x.Start..x.End]}"));
    }

    [Theory]
    [InlineData("a :b ?c $1 d$e ¥2 #f @g `h i\u3000j", "Word a", "Operator :", "Word b", "Operator ?", "Word c", "Operator $", "Number 1", "Word d$e", "Operator ¥", "Number 2", "Variable #f", "Variable @g", "Operator `", "Word h", "Word i", "Word j")]
    [InlineData("a -- b\rc -- d\u2028e\nf", "Word a", "Word c", "Word f")]
    [InlineData("\u0001a\u0085b\u00A0c\u200Bd\u2029e", "Word a", "Word b", "Word c", "Word d", "Word e")]
    [InlineData("a /* b /* c */ d */ e", "Word a", "Word e")]
    [InlineData("a /* /*/ b */ c */ d", "Word a", "Word d")]
    [InlineData("a /* b */ c /* d /* e */", "Word a", "Word c")]
    [InlineData("a /**/ b /***/ c", "Word a", "Word b", "Word c")]
    public void TextIsSplitAsSqlServerDoes(string source, params string[] tokens)
    {
        Assert.Equal(tokens, SqlScanner.Scan(source, SqlSyntax.SqlServer).Select(x => $"{x.Kind} {source[x.Start..x.End]}"));
    }

    [Theory]
    [InlineData("a$1 $1 $12a $$b;$$ $c1$d$$;$c1$e", "Word a$1", "Variable $1", "Variable $12", "Word a", "StringLiteral $$b;$$", "StringLiteral $c1$d$$;$c1$", "Word e")]
    [InlineData("$a b $ $a$b$c$a$ $名$;$名$", "Operator $", "Word a", "Word b", "Operator $", "StringLiteral $a$b$c$a$", "StringLiteral $名$;$名$")]
    [InlineData("$$ a; $", "StringLiteral $$ a; $")]
    [InlineData("E'a\\';' e'b\\\\' 'c\\' _e'd\\'", "StringLiteral E'a\\';'", "StringLiteral e'b\\\\'", "StringLiteral 'c\\'", "Word _e", "StringLiteral 'd\\'")]
    [InlineData("E'a''\\'' E 'b\\' e", "StringLiteral E'a''\\''", "Word E", "StringLiteral 'b\\'", "Word e")]
    [InlineData("E'a' -- x\n \t'\\';' b", "StringLiteral E'a' -- x\n \t'\\';'", "Word b")]
    [InlineData("E'a' '\\' b", "StringLiteral E'a'", "StringLiteral '\\'", "Word b")]
    [InlineData("E'a'\n/* */ '\\' b", "StringLiteral E'a'", "StringLiteral '\\'", "Word b")]
    [InlineData("E'a\\", "StringLiteral E'a\\")]
    [InlineData("E'a", "StringLiteral E'a")]
    [InlineData("E'a' -- b", "StringLiteral E'a'")]
    [InlineData("a[1] @b #c ?d :e `f`", "Word a", "Operator [", "Number 1", "Operator ]", "Operator @", "Word b", "Operator #", "Word c", "Operator ?", "Word d", "Operator :", "Word e", "Operator `", "Word f", "Operator `")]
    [InlineData("a\u00A0b\u3000c\v\fd", "Word a\u00A0b\u3000c", "Word d")]
    [InlineData("a -- b\rc /* d /* e */ f */ g", "Word a", "Word c", "Word g")]
    public void TextIsSplitAsPostgresDoes(string source, params string[] tokens)
    {
        Assert.Equal(tokens, SqlScanner.Scan(source, SqlSyntax.Postgres).Select(x => $"{x.Kind} {source[x.Start..x.End]}"));
    }

    [Theory]
    [InlineData("`a``;` \"b\\\";\"\"\" 'c\\';''e' `d\\` e", "Name `a``;`", "StringLiteral \"b\\\";\"\"\"", "StringLiteral 'c\\';''e'", "Name `d\\`", "Word e")]
    [InlineData("'a' '\\'' b 'c\\", "StringLiteral 'a'", "StringLiteral '\\''", "Word b", "StringLiteral 'c\\")]
    [InlineData("a # b ' ;\nc #\rd\ne", "Word a", "Word c", "Word e")]
    [InlineData("1--2 --\ta\nb --c -- d\n--", "Number 1", "Operator -", "Operator -", "Number 2", "Word b", "Operator -", "Operator -", "Word c")]
    [InlineData("a--\u0001b", "Word a")]
    [InlineData("1abc 1e 1e5 1e5a 1e+5 1e+ 1ex 2.5 2.5e-3 .5 0x1F 0x1G 0x", "Word 1abc", "Word 1e", "Number 1e5", "Number 1e5", "Word a", "Number 1e+5", "Word 1e", "Operator +", "Word 1ex", "Number 2.5", "Number 2.5e-3", "Operator .", "Number 5", "Number 0x1F", "Word 0x1G", "Word 0x")]
    [InlineData("a$b $c $1 $ $$d;$$ $e1$ $$ $e1$ f$$g$$", "Word a$b", "Word $c", "Word $1", "Word $", "StringLiteral $$d;$$", "StringLiteral $e1$ $$ $e1$", "Word f$$g$$")]
    [InlineData("@a @@global.b @'c;' @`d;` 'e'@'f'", "Variable @a", "Operator @", "Variable @global", "Operator .", "Word b", "Operator @", "StringLiteral 'c;'", "Operator @", "Name `d;`", "StringLiteral 'e'", "Operator @", "StringLiteral 'f'")]
    [InlineData("a /* /* b */ c /*+ d */ e", "Word a", "Word c", "Word e")]
    [InlineData("/*!50003 a */ b /*!080400 c*/ /*! d */ /*!123 e */", "Operator /*!50003", "Word a", "Operator */", "Word b", "Operator /*!080400", "Word c", "Operator */", "Operator /*!", "Word d", "Operator */", "Operator /*!", "Number 123", "Word e", "Operator */")]
    [InlineData("/*! a /* b */ c */* d", "Operator /*!", "Word a", "Word c", "Operator */", "Operator *", "Word d")]
    [InlineData("/*! a */ 1*/* b */2", "Operator /*!", "Word a", "Operator */", "Number 1", "Operator *", "Number 2")]
    [InlineData("1*/* a */2", "Number 1", "Operator *", "Number 2")]
    [InlineData("a\u00A0b\u3000c ? :d", "Word a\u00A0b\u3000c", "Operator ?", "Operator :", "Word d")]
    public void TextIsSplitAsMySqlDoes(string source, params string[] tokens)
    {
        Assert.Equal(tokens, SqlScanner.Scan(source, SqlSyntax.MySql).Select(x => $"{x.Kind} {source[x.Start..x.End]}"));
    }

    [Fact]
    public void TextIsScannedFromPosition()
    {
        const string source = "a$$\nb$$ c\nd";

        Assert.Equal(["b$$", "c", "d"], SqlScanner.Scan(source, 4, SqlSyntax.MySql).Select(x => source[x.Start..x.End]));
        Assert.Equal([true, false, true], SqlScanner.Scan(source, 4, SqlSyntax.MySql).Select(static x => x.IsLineStart));
        Assert.Equal([false, true], SqlScanner.Scan(source, 7, SqlSyntax.MySql).Select(static x => x.IsLineStart));
    }

    [Theory]
    [InlineData("a b\n c\r\n\r\nd\re", "a", "c", "d", "e")]
    [InlineData("a /* \n */ b\n/* x */ c d", "a", "c")]
    [InlineData("a -- x\nb", "a", "b")]
    [InlineData("  a", "a")]
    public void FirstTokenOfLineIsMarked(string source, params string[] tokens)
    {
        Assert.Equal(tokens, SqlScanner.Scan(source, SqlSyntax.Sqlite).Where(static x => x.IsLineStart).Select(x => source[x.Start..x.End]));
    }

    [Fact]
    public void WordIsComparedIgnoringCase()
    {
        const string source = "Create \"create\" creates";
        var tokens = SqlScanner.Scan(source, SqlSyntax.Sqlite).ToList();

        Assert.Equal([true, false, false], tokens.Select(static x => x.IsWord(source, "CREATE")));
    }
}
