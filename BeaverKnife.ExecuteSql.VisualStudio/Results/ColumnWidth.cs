namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

internal static class ColumnWidth
{
    private const double Padding = 16;

    private const double Minimum = 48;

    private const double Maximum = 400;

    private const double NarrowCharacter = 3.6;

    private const double NormalCharacter = 6.6;

    private const double UpperCharacter = 8.4;

    private const double WideCharacter = 12.5;

    public static int Calculate(string name, IEnumerable<string?> values)
    {
        var width = values.Select(static x => Measure(x ?? TableLayout.NullText)).Append(Measure(name)).Max();
        return (int)Math.Clamp(Math.Ceiling(width + Padding), Minimum, Maximum);
    }

    private static double Measure(string text)
    {
        var width = 0.0;
        foreach (var c in text)
        {
            if ((c is '\r' or '\n') || (width > Maximum))
            {
                break;
            }

            width += Measure(c);
        }

        return width;
    }

    private static double Measure(char value) => value switch
    {
        >= '\uFF61' and <= '\uFF9F' => NormalCharacter,
        >= '\u2E80' => WideCharacter,
        >= 'A' and <= 'Z' => UpperCharacter,
        'm' or 'w' => UpperCharacter,
        ' ' or 'i' or 'j' or 'l' or '.' or ',' or ':' or ';' or '\'' or '|' => NarrowCharacter,
        _ => NormalCharacter
    };
}
