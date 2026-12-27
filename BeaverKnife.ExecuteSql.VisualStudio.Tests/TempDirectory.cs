namespace BeaverKnife.ExecuteSql.VisualStudio;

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

    public void Dispose()
    {
        Directory.Delete(Path, true);
    }
}
