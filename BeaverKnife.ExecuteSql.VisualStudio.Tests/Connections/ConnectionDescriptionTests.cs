namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

public sealed class ConnectionDescriptionTests
{
    [Theory]
    [InlineData("Data Source=App/app.db;Password=secret", "App/app.db")]
    [InlineData("Server=localhost;Database=Sample;User ID=sa;Password=secret", "localhost / Sample")]
    [InlineData("Host=db01;Database=sales;Username=app;Password=secret", "db01 / sales")]
    [InlineData("data source=.;Initial Catalog='a;b';Pwd=secret", ". / a;b")]
    [InlineData("Password=secret", "")]
    [InlineData("Data Source=a.db;secret", "")]
    public void ServerAndDatabaseAreShown(string connectionString, string expected)
    {
        Assert.Equal(expected, ConnectionDescription.Create(connectionString));
    }
}
