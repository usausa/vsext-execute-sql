namespace BeaverKnife.ExecuteSql.Core.Configuration;

public static class ConfigurationResolver
{
    public static string? Find(string directory)
    {
        var current = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        while (current is not null)
        {
            if (GetPaths(current).Any(File.Exists))
            {
                return current;
            }

            current = Path.GetDirectoryName(current);
        }

        return null;
    }

    public static ResolvedConfiguration Resolve(string directory)
    {
        var errors = new List<ConfigurationError>();
        var builder = new SettingsBuilder(errors);
        foreach (var path in GetPaths(directory).Where(File.Exists))
        {
            builder.Apply(ConfigurationFileReader.Read(path, errors));
        }

        var settings = builder.Build();
        return new ResolvedConfiguration(directory, settings, errors.OrderBy(static x => x.Path, StringComparer.Ordinal).ThenBy(static x => x.Line).ToList());
    }

    public static IReadOnlyList<string> GetPaths(string directory) =>
        [Path.Combine(directory, ConfigurationKeys.FileName), Path.Combine(directory, ConfigurationKeys.UserFileName)];
}
