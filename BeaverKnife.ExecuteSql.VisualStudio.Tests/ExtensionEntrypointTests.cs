namespace BeaverKnife.ExecuteSql.VisualStudio;

public sealed class ExtensionEntrypointTests
{
    [Fact]
    public void MetadataHasIdentifier()
    {
        using var extension = new ExtensionEntrypoint();

        Assert.Equal("BeaverKnife.ExecuteSql", extension.ExtensionConfiguration.Metadata?.Id);
    }
}
