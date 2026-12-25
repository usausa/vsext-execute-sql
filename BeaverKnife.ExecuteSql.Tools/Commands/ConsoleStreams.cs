namespace BeaverKnife.ExecuteSql.Tools.Commands;

using System.Text;

internal static class ConsoleStreams
{
    private const char EndOfInput = (char)0x1A;

    static ConsoleStreams()
    {
        if (OperatingSystem.IsWindows())
        {
            Console.InputEncoding = Encoding.Unicode;
            Console.OutputEncoding = Encoding.Unicode;
        }
    }

    public static Stream OpenInput() =>
        Console.IsInputRedirected || !OperatingSystem.IsWindows() ? Console.OpenStandardInput() : ReadLines();

    private static MemoryStream ReadLines()
    {
        var text = new StringBuilder();
        while ((Console.ReadLine() is { } line) && !line.StartsWith(EndOfInput))
        {
            text.AppendLine(line);
        }

        return new MemoryStream(Encoding.UTF8.GetBytes(text.ToString()));
    }

    public static Stream OpenOutput() => Transcode(Console.OpenStandardOutput(), Console.IsOutputRedirected);

    public static Stream OpenError() => Transcode(Console.OpenStandardError(), Console.IsErrorRedirected);

    private static Stream Transcode(Stream stream, bool isRedirected) =>
        isRedirected ? stream : Encoding.CreateTranscodingStream(stream, Console.OutputEncoding, Encoding.UTF8);
}
