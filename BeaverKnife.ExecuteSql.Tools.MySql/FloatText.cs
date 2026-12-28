namespace BeaverKnife.ExecuteSql.Tools.MySql;

using System.Globalization;

internal static class FloatText
{
    private const int MinPosition = -14;

    private const int MaxPosition = 15;

    public static string Format(double value) => Arrange(value.ToString(CultureInfo.InvariantCulture), false);

    public static string Format(float value) => Arrange(value.ToString(CultureInfo.InvariantCulture), false);

    public static string Format(double value, int scale)
    {
        var text = Arrange(value.ToString(CultureInfo.InvariantCulture), true);
        var index = text.IndexOf('.', StringComparison.Ordinal);
        var length = index < 0 ? 0 : text.Length - index - 1;
        if (length > scale)
        {
            return value.ToString($"F{scale}", CultureInfo.InvariantCulture);
        }

        return (length == 0) && (scale > 0) ? $"{text}.{new string('0', scale)}" : text.PadRight(text.Length + scale - length, '0');
    }

    private static string Arrange(string text, bool isFixed)
    {
        var sign = text[0] == '-' ? "-" : string.Empty;
        var parts = text[sign.Length..].Split('E');
        var number = parts[0].Split('.');
        var source = String.Concat(number);
        var digits = source.TrimStart('0');
        if (digits.Length == 0)
        {
            return text;
        }

        var position = number[0].Length - (source.Length - digits.Length) + (parts.Length == 1 ? 0 : Int32.Parse(parts[1], CultureInfo.InvariantCulture));
        digits = digits.TrimEnd('0');
        if (!isFixed && ((position < MinPosition) || ((position > MaxPosition) && (digits.Length <= position))))
        {
            var fraction = digits.Length == 1 ? string.Empty : $".{digits[1..]}";
            return String.Create(CultureInfo.InvariantCulture, $"{sign}{digits[0]}{fraction}e{position - 1}");
        }

        if (position <= 0)
        {
            return $"{sign}0.{new string('0', -position)}{digits}";
        }

        return digits.Length <= position ? $"{sign}{digits.PadRight(position, '0')}" : $"{sign}{digits[..position]}.{digits[position..]}";
    }
}
