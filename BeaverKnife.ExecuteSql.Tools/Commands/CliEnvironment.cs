namespace BeaverKnife.ExecuteSql.Tools.Commands;

public sealed record CliEnvironment(
    string CurrentDirectory,
    Func<Stream> OpenInput,
    Func<Stream> OpenOutput,
    Func<Stream> OpenError,
    Action<string> ChangeDirectory,
    bool IsTerminal)
{
    public static CliEnvironment CreateConsole() => new(
        Directory.GetCurrentDirectory(),
        ConsoleStreams.OpenInput,
        ConsoleStreams.OpenOutput,
        ConsoleStreams.OpenError,
        Directory.SetCurrentDirectory,
        !Console.IsInputRedirected && !Console.IsErrorRedirected);
}
