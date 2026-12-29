namespace BeaverKnife.ExecuteSql.Tools.Output;

using System.Globalization;
using System.Text;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;

internal static class PlanText
{
    private const int MaxTitleWidth = 100;

    private const string Ellipsis = "...";

    public static string FormatTitle(PlanStatement statement)
    {
        var text = TableText.Escape(String.Join(' ', statement.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
        if (TextWidth.Measure(text) <= MaxTitleWidth)
        {
            return text;
        }

        var result = new StringBuilder();
        var width = Ellipsis.Length;
        foreach (var rune in text.EnumerateRunes())
        {
            width += TextWidth.Measure(rune);
            if (width > MaxTitleWidth)
            {
                break;
            }

            result.Append(rune);
        }

        return result.Append(Ellipsis).ToString();
    }

    public static string FormatSummary(PlanEvent plan)
    {
        var parts = new List<string> { plan.Mode == PlanMode.Actual ? "actual plan" : "estimated plan" };
        if (plan.Statement.ElapsedMs is { } elapsed)
        {
            parts.Add($"{FormatTime(elapsed)} ms");
        }

        if (plan.Statement.Cost is { } cost)
        {
            parts.Add($"cost {FormatCost(cost)}");
        }

        return $"({String.Join(", ", parts)})";
    }

    public static IEnumerable<string> GetNotes(PlanStatement statement) =>
    [
        .. statement.Properties.Select(static x => $"{x.Name}: {x.Value}"),
        .. statement.Warnings.Select(static x => $"warning: {x}"),
        .. statement.Root.Enumerate().SelectMany(static x => x.Warnings.Select(warning => $"warning: {FormatName(x)}: {warning}")),
        .. statement.Suggestions.Select(static x => $"suggestion: {x}")
    ];

    private static string FormatName(PlanOperator value) => value.Target is null ? value.Name : $"{value.Name} {FormatTarget(value.Target)}";

    public static string? FormatTarget(PlanObject? value)
    {
        if (value is null)
        {
            return null;
        }

        var name = String.Join('.', new[] { value.Table, value.Index }.Where(static x => x is not null));
        return (value.Alias is null) || (value.Alias == value.Table) ? name : $"{name} {value.Alias}";
    }

    public static string FormatTime(double value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    private static string FormatCost(double value) => value.ToString(value < 10 ? "0.####" : "0", CultureInfo.InvariantCulture);

    public static string FormatNumber(double value) => value.ToString(Math.Abs(value) < 10 ? "0.##" : "0", CultureInfo.InvariantCulture);
}
