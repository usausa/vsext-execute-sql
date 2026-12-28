namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using BeaverKnife.ExecuteSql.Core.Configuration;

public sealed class SelectionSaverTests : IDisposable
{
    private readonly TempDirectory directory = new();

    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public async Task FileInGitIsWarned()
    {
        await directory.InitializeGitAsync("!*.user");

        Assert.Equal("'.execute-sql.json.user' is not ignored by git. Add '*.user' to '.gitignore'.", await SaveAsync("a"));
        Assert.Null(await SaveAsync("b"));
    }

    [Fact]
    public async Task IgnoredFileIsNotWarned()
    {
        await directory.InitializeGitAsync("*.user");

        Assert.Null(await SaveAsync("a"));
    }

    [Fact]
    public async Task FileOutsideGitIsNotWarned()
    {
        Assert.Null(await SaveAsync("a"));
    }

    [Fact]
    public void ErrorIsReturned()
    {
        directory.Write(ConfigurationKeys.UserFileName, "{");

        var (error, isCreated) = SelectionSaver.Save(directory.Path, "a");

        Assert.Equal(ConfigurationKeys.UserFileName, Path.GetFileName(error?.Path));
        Assert.False(isCreated);
    }

    private async Task<string?> SaveAsync(string name)
    {
        var (error, isCreated) = SelectionSaver.Save(directory.Path, name);

        Assert.Null(error);
        return isCreated ? await SelectionSaver.FindWarningAsync(directory.Path).ConfigureAwait(true) : null;
    }
}
