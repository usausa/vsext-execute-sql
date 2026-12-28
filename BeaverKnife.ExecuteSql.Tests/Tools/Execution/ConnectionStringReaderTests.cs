namespace BeaverKnife.ExecuteSql.Tools.Execution;

using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;

public sealed class ConnectionStringReaderTests
{
    [Fact]
    public void ConnectionStringIsRead()
    {
        var builder = ConnectionStringReader.Read<SqlConnectionStringBuilder>("Server=db01;Database=Sales;Password=\"a;b=c\";TrustServerCertificate=yes");

        Assert.Equal(("db01", "Sales", "a;b=c", true), (builder.DataSource, builder.InitialCatalog, builder.Password, builder.TrustServerCertificate));
    }

    [Theory]
    [InlineData("Server=db01;Password=secret;hidden", "The format of the connection string is invalid. Enclose a value that contains ';' in double quotes.")]
    [InlineData("Server=db01;Password=secret;hidden=1", "Keyword 3 in the connection string is not supported. Enclose a value that contains ';' in double quotes.")]
    [InlineData("Server=db01;Encrypt=secret", "The value of 'encrypt' in the connection string is invalid.")]
    [InlineData("Server=db01;Connect Timeout=secret", "The value of 'connect timeout' in the connection string is invalid.")]
    [InlineData("Server=db01;Connect Timeout=99999999999", "The value of 'connect timeout' in the connection string is invalid.")]
    public void ProblemIsShownWithoutValue(string connectionString, string expected)
    {
        var exception = Assert.Throws<ConnectionException>(() => ConnectionStringReader.Read<SqlConnectionStringBuilder>(connectionString));

        Assert.Equal((expected, null, null), (exception.Message, exception.Code, exception.InnerException));
    }

    [Theory]
    [InlineData("Data Source=a.db;secret=1", "Keyword 2 in the connection string is not supported. Enclose a value that contains ';' in double quotes.")]
    [InlineData("Data Source=a.db;Mode=secret", "The value of 'mode' in the connection string is invalid.")]
    public void ProblemOfSqliteIsShownWithoutValue(string connectionString, string expected)
    {
        Assert.Equal(expected, Assert.Throws<ConnectionException>(() => ConnectionStringReader.Read<SqliteConnectionStringBuilder>(connectionString)).Message);
    }
}
