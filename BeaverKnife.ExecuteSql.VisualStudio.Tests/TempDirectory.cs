namespace BeaverKnife.ExecuteSql.VisualStudio;

using BeaverKnife.ExecuteSql.VisualStudio.Execution;

internal sealed class TempDirectory : IDisposable
{
    public TempDirectory(string suffix = "")
    {
        Path = Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"execute-sql-{Guid.NewGuid():N}{suffix}")).FullName;
    }

    public string Path { get; }

    public string Write(string name, string content)
    {
        var path = System.IO.Path.Combine(Path, name);
        File.WriteAllText(path, content);
        return path;
    }

    public async Task InitializeGitAsync(string ignore)
    {
        Write(".gitignore", ignore);
        await ProcessRunner.RunAsync("git", ["init", "-q"], Path, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    public void Dispose()
    {
        Directory.Delete(Path, true);
    }
}
