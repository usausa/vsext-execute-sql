namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using System.Text.RegularExpressions;

using BeaverKnife.ExecuteSql.Tools.Plans;

internal static partial class PostgresPlanUsage
{
    private const string CtePrefix = "CTE ";

    public static void Separate(PostgresPlanNode root)
    {
        foreach (var node in root.Enumerate())
        {
            foreach (var plan in node.Children.Where(static x => x.IsInitPlan))
            {
                plan.SubtractFrom(FindUsers(node, plan.SubplanName ?? string.Empty));
            }
        }
    }

    private static List<PostgresPlanNode> FindUsers(PostgresPlanNode node, string name)
    {
        if (name.StartsWith(CtePrefix, StringComparison.Ordinal))
        {
            return node.Enumerate().Where(x => (x.Name == "CTE Scan") && (x.Element.FindText("CTE Name") == name[CtePrefix.Length..])).ToList();
        }

        var parameters = ParameterPattern.Matches(name).Select(static x => x.Value).ToHashSet();
        return [FindEvaluators(node, x => HasReference(x, name, parameters)).MaxBy(static x => x.SelfMs) ?? node];
    }

    private static IEnumerable<PostgresPlanNode> FindEvaluators(PostgresPlanNode node, Func<PostgresPlanNode, bool> isUser)
    {
        if (node.IsGather)
        {
            return node.Enumerate().Any(isUser) ? [node] : [];
        }

        var users = node.Children.SelectMany(x => FindEvaluators(x, isUser));
        return isUser(node) ? users.Prepend(node) : users;
    }

    private static bool HasReference(PostgresPlanNode node, string name, HashSet<string> parameters) => node.Element.EnumerateObject()
        .Where(static x => x.Name is not ("Plans" or "Subplan Name"))
        .Select(static x => x.Value.FormatText())
        .Any(x => x.Contains($"({name})", StringComparison.Ordinal) || ParameterPattern.Matches(x).Any(y => parameters.Contains(y.Value)));

    [GeneratedRegex(@"\$[0-9]+")]
    private static partial Regex ParameterPattern { get; }
}
