namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.VisualStudio.Resources;

using Microsoft.VisualStudio.Extensibility.Shell.FileDialog;

internal sealed class PlanFile
{
    public PlanFile(string sqlPath, PlanEvent plan, int? number)
    {
        var extension = GetExtension(plan.Format);
        var suffix = number is null ? string.Empty : $"-{number}";
        Text = plan.Raw;
        Options = new FileDialogOptions
        {
            Title = Strings.SavePlanTitle,
            InitialDirectory = Path.GetDirectoryName(sqlPath) ?? string.Empty,
            InitialFileName = $"{Path.GetFileNameWithoutExtension(sqlPath)}{suffix}{extension}",
            Filters = new DialogFilters(new DialogFilter("Execution plan", $"*{extension}"))
        };
    }

    public string Text { get; }

    public FileDialogOptions Options { get; }

    private static string GetExtension(string format) => format switch
    {
        "sqlserver-xml" => ".sqlplan",
        "postgres-json" or "mysql-json" => ".json",
        _ => ".txt"
    };
}
