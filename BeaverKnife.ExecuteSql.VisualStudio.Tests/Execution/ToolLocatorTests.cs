namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

public sealed class ToolLocatorTests : IDisposable
{
    private readonly TempDirectory directory = new();

    public void Dispose()
    {
        directory.Dispose();
    }

    [Theory]
    [InlineData("tool.cmd")]
    [InlineData("tool.exe")]
    public void ToolIsFound(string name)
    {
        var path = directory.Write(name, string.Empty);

        Assert.Equal(path, ToolLocator.Find(directory.Path, "tool"));
    }

    [Fact]
    public void MissingToolIsNull()
    {
        Assert.Null(ToolLocator.Find(directory.Path, "tool"));
    }
}
