namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using System.Text.RegularExpressions;

using BeaverKnife.ExecuteSql.Core.Configuration;

public sealed class ConfigurationTemplateTests : IDisposable
{
    private readonly TempDirectory directory = new();

    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public async Task TemplateHasNoConnection()
    {
        await ConfigurationTemplate.WriteAsync(Path.Combine(directory.Path, ConfigurationKeys.FileName));

        var configuration = ConfigurationResolver.Resolve(directory.Path);
        Assert.Empty(configuration.Errors);
        Assert.Empty(configuration.Settings!.Connections);
    }

    [Fact]
    public void ExamplesAreValid()
    {
        directory.Write(ConfigurationKeys.FileName, Regex.Replace(ConfigurationTemplate.Content, "// (?=[ \"}])", string.Empty));

        var configuration = ConfigurationResolver.Resolve(directory.Path);
        Assert.Empty(configuration.Errors);
        Assert.Equal(DatabaseProvider.All, configuration.Settings!.Connections.Select(static x => x.Provider));
    }

    [Fact]
    public async Task ExistingFileIsKept()
    {
        var path = directory.Write(ConfigurationKeys.FileName, "text");

        await Assert.ThrowsAsync<IOException>(() => ConfigurationTemplate.WriteAsync(path));

        Assert.Equal("text", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
    }
}
