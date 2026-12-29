namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using System.Globalization;

internal static class PlanFormat
{
    public static string FormatTime(double? value) => Format(value, "N2");

    public static string FormatCost(double? value) => Format(value, value < 10 ? "0.####" : "N0");

    public static string FormatNumber(double? value) => Format(value, value < 10 ? "0.##" : "N0");

    public static string FormatShortNumber(double value) => value < 1_000_000 ? FormatNumber(value) : $"{Format(value / 1_000_000, "#,0.#")}M";

    public static string FormatPercentage(double? value) => value is null ? string.Empty : $"{Format(value, "0.0")}%";

    public static string FormatFactor(double? value) => value switch
    {
        null => string.Empty,
        >= 1.05 => $"↑ {FormatMultiple(value.Value)}",
        <= 0.95 => $"↓ {FormatMultiple(1 / value.Value)}",
        _ => "1"
    };

    private static string FormatMultiple(double value) => Format(value, value < 10 ? "0.#" : "N0");

    private static string Format(double? value, string format) => value?.ToString(format, CultureInfo.InvariantCulture) ?? string.Empty;
}
