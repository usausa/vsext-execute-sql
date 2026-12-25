namespace BeaverKnife.ExecuteSql.Tools.Commands;

public sealed record CliEnvironment(
    TextWriter Output,
    TextWriter Error,
    Func<Stream> OpenInput,
    Func<Stream> OpenOutput,
    Action<string> ChangeDirectory)
{
    public static CliEnvironment CreateConsole() => new(
        Console.Out,
        Console.Error,
        Console.OpenStandardInput,
        Console.OpenStandardOutput,
        Directory.SetCurrentDirectory);
}
