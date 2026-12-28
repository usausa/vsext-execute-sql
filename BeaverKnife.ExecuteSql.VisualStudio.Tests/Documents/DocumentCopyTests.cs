namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

public sealed class DocumentCopyTests
{
    [Fact]
    public void FirstPathIsNotSharedWithOthers()
    {
        const string path = @"C:\App\query.sql";

        Assert.NotEqual(path, new DocumentCopy(path).Path);
    }

    [Theory]
    [InlineData(@"C:\App\query.sql")]
    [InlineData(@"C:\日本語.sql")]
    public void PathsAreSameFile(string path)
    {
        var copy = new DocumentCopy(path);
        var paths = new HashSet<string>(StringComparer.Ordinal) { path };
        for (var i = 0; i < 8; i++)
        {
            Assert.Equal(path, copy.Path, StringComparer.OrdinalIgnoreCase);
            Assert.True(paths.Add(copy.Path) || (i == 0));
            copy = copy.Next();
        }
    }
}
