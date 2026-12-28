namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

public sealed class ConfigurationLocatorTests
{
    private readonly FakeSolutionService solution = new();

    private readonly ConfigurationLocator locator;

    public ConfigurationLocatorTests()
    {
        locator = new ConfigurationLocator(solution);
    }

    private static string UnsavedPath => Path.Combine(Path.GetTempPath(), "query.sql");

    [Theory]
    [InlineData(null)]
    [InlineData(@"C:\App")]
    public async Task SqlDirectoryIsUsed(string? directory)
    {
        solution.Directory = directory;

        Assert.Equal(@"C:\Other\Sql", await locator.GetDirectoryAsync(@"C:\Other\Sql\query.sql"));
    }

    [Fact]
    public async Task SolutionIsUsedForUnsavedQuery()
    {
        solution.Directory = @"C:\App";

        Assert.Equal(@"C:\App", await locator.GetDirectoryAsync(UnsavedPath));
        Assert.Equal(@"C:\App", await locator.FindNewDirectoryAsync(UnsavedPath));
    }

    [Fact]
    public async Task UnsavedQueryWithoutSolutionHasNoNewDirectory()
    {
        Assert.Equal(Path.GetDirectoryName(UnsavedPath), await locator.GetDirectoryAsync(UnsavedPath));
        Assert.Null(await locator.FindNewDirectoryAsync(UnsavedPath));
    }

    [Theory]
    [InlineData(null, @"C:\App\Sql")]
    [InlineData(@"C:\App", @"C:\App")]
    [InlineData(@"c:\app\", @"c:\app\")]
    [InlineData(@"C:\App\Sql", @"C:\App\Sql")]
    [InlineData(@"C:\Ap", @"C:\App\Sql")]
    [InlineData(@"C:\App\Sql\Sub", @"C:\App\Sql")]
    [InlineData(@"C:\", @"C:\")]
    public async Task NewDirectoryDependsOnSolution(string? directory, string expected)
    {
        solution.Directory = directory;

        Assert.Equal(expected, await locator.FindNewDirectoryAsync(@"C:\App\Sql\query.sql"));
    }
}
