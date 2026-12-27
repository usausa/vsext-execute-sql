namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

public sealed class FileLocationTests
{
    [Theory]
    [InlineData(@"C:\App\query.sql")]
    [InlineData(@"C:\a&b #1%20\query.sql")]
    [InlineData(@"C:\%41\100%\日本 語.sql")]
    [InlineData(@"\\server\share\a#b.sql")]
    public void UriHasSamePath(string path)
    {
        Assert.Equal(path, new FileLocation(path, 1, 1).ToUri().LocalPath);
    }
}
