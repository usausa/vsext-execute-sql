namespace BeaverKnife.ExecuteSql.Tools.Output;

using System.Buffers;
using System.Text;

internal static class TableText
{
    public const char LineBreak = '\n';

    private const int TabWidth = 8;

    private static readonly SearchValues<char> Controls = SearchValues.Create(
        [.. Enumerable.Range(0, 0xA0).Select(static x => (char)x).Where(static x => Char.IsControl(x) && (x != LineBreak))]);

    public static string Escape(string text)
    {
        if (!text.AsSpan().ContainsAny(Controls))
        {
            return text;
        }

        var result = new StringBuilder(text.Length);
        foreach (var line in text.Replace("\r\n", "\n", StringComparison.Ordinal).Split(LineBreak))
        {
            AppendLine(result, line);
            result.Append(LineBreak);
        }

        return result.ToString(0, result.Length - 1);
    }

    private static void AppendLine(StringBuilder result, ReadOnlySpan<char> line)
    {
        var width = 0;
        while (line.IndexOfAny(Controls) is var index and >= 0)
        {
            width += Append(result, line[..index]);
            width += Append(result, EscapeControl(line[index], width));
            line = line[(index + 1)..];
        }

        result.Append(line);
    }

    private static int Append(StringBuilder result, ReadOnlySpan<char> text)
    {
        result.Append(text);
        return TextWidth.Measure(text);
    }

    private static string EscapeControl(char value, int width) => value switch
    {
        '\t' => new string(' ', TabWidth - (width % TabWidth)),
        '\r' => @"\r",
        _ when Char.IsAscii(value) => $@"\x{(int)value:X2}",
        _ => $@"\u{(int)value:X4}"
    };
}
