namespace BeaverKnife.ExecuteSql.Core.Configuration;

using System.Data.Common;

public sealed class ConnectionStringExpanderTests
{
    private const string First = "EXECUTE_SQL_TESTS_FIRST";

    private const string Second = "EXECUTE_SQL_TESTS_SECOND";

    private const string Missing = "EXECUTE_SQL_TESTS_MISSING";

    [Theory]
    [InlineData("")]
    [InlineData("Server=a;  Password = b ")]
    [InlineData("Server=a;Password=$env:X;Application Name=${X}")]
    public void TextWithoutVariableIsKept(string connectionString)
    {
        Assert.Equal(connectionString, ConnectionStringExpander.Expand(connectionString, out var missingVariables));
        Assert.Empty(missingVariables);
    }

    [Theory]
    [InlineData("value")]
    [InlineData("a;b=c")]
    [InlineData(" a'b\"c ")]
    [InlineData("${env:EXECUTE_SQL_TESTS_MISSING}")]
    [InlineData("日本")]
    public void ValueIsKeptAsOneItem(string value)
    {
        Environment.SetEnvironmentVariable(First, value);

        var result = ConnectionStringExpander.Expand($"Server=a;Password=${{env:{First}}};Database=b", out var missingVariables);

        Assert.Empty(missingVariables);
        var builder = new DbConnectionStringBuilder { ConnectionString = result };
        Assert.Equal(3, builder.Count);
        Assert.Equal("a", builder["Server"]);
        Assert.Equal(value, builder["Password"]);
        Assert.Equal("b", builder["Database"]);
    }

    [Fact]
    public void VariablesInTextAreReplaced()
    {
        Environment.SetEnvironmentVariable(Second, "x");

        var result = ConnectionStringExpander.Expand($"Data Source=\"a;${{env:{Second}}}/${{env:{Second}}}.db\";Password=${{env:{Second}", out _);

        var builder = new DbConnectionStringBuilder { ConnectionString = result };
        Assert.Equal("a;x/x.db", builder["Data Source"]);
        Assert.Equal($"${{env:{Second}", builder["Password"]);
    }

    [Fact]
    public void MissingVariablesAreReturned()
    {
        var result = ConnectionStringExpander.Expand($"Server=${{env:{Missing}_1}};User ID=${{env:}};Password=a${{env:{Missing}_2}}", out var missingVariables);

        Assert.Null(result);
        Assert.Equal([$"{Missing}_1", string.Empty, $"{Missing}_2"], missingVariables);
    }
}
