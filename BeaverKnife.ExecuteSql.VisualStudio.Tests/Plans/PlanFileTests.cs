namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

public sealed class PlanFileTests
{
    [Theory]
    [InlineData("sqlserver-xml", "query.sqlplan", "*.sqlplan")]
    [InlineData("postgres-json", "query.json", "*.json")]
    [InlineData("mysql-json", "query.json", "*.json")]
    [InlineData("mysql-tree", "query.txt", "*.txt")]
    [InlineData("sqlite-text", "query.txt", "*.txt")]
    public void NameIsMadeFromFormat(string format, string name, string filter)
    {
        var file = new PlanFile(@"C:\App\query.sql", PlanSamples.CreateEvent() with { Format = format }, null);

        Assert.Equal(name, file.Options.InitialFileName);
        Assert.Equal(@"C:\App", file.Options.InitialDirectory);
        Assert.Equal([filter], file.Options.Filters.Filters.Single().Filters);
    }
}
