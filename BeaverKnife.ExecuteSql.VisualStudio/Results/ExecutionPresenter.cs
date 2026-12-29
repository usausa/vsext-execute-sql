namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using System.Globalization;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.VisualStudio.Documents;
using BeaverKnife.ExecuteSql.VisualStudio.Execution;
using BeaverKnife.ExecuteSql.VisualStudio.Plans;

internal sealed class ExecutionPresenter
{
    private const int MaxTables = 100;

    private const int MaxPlans = 100;

    private readonly ResultModel model;

    private readonly SqlSource source;

    private readonly DatabaseProvider provider;

    private readonly string connection;

    private readonly Func<PlanEvent, PlanTab> createPlanTab;

    private readonly List<ResultSetEndEvent> results = [];

    private TableColumn[] columns = [];

    private TableTab? table;

    private PlanTab? planTab;

    private int planCount;

    private int cutCount;

    private bool isStarted;

    private bool hasError;

    private EndEvent? completion;

    public ExecutionPresenter(ResultModel model, SqlSource source, DatabaseProvider provider, string connection, Func<PlanEvent, PlanTab> createPlanTab)
    {
        this.model = model;
        this.source = source;
        this.provider = provider;
        this.connection = connection;
        this.createPlanTab = createPlanTab;
    }

    public bool IsUpdateRequired { get; private set; }

    public void Receive(ExecutionEvent value)
    {
        switch (value)
        {
            case StartEvent:
                Restart();
                break;
            case ResultSetEvent resultSet:
                columns = resultSet.Columns.Select(static x => new TableColumn(x)).ToArray();
                table = null;
                cutCount = 0;
                break;
            case RowsEvent rows:
                cutCount += rows.Cut.Count;
                ShowRows(rows.Rows);
                break;
            case ResultSetEndEvent resultSetEnd:
                CompleteTable(resultSetEnd);
                break;
            case PlanEvent plan:
                ShowPlan(plan);
                break;
            case AffectedEvent affected:
                Add(MessageKind.Information, String.Create(CultureInfo.InvariantCulture, $"({affected.Rows:N0} {(affected.Rows == 1 ? "row" : "rows")} affected)"));
                break;
            case MessageEvent message:
                Add(message.Severity == MessageSeverity.Warning ? MessageKind.Warning : MessageKind.Information, message.Text);
                break;
            case ErrorEvent { Code: ErrorEvent.ProtocolCode } error:
                ShowRejection(error);
                break;
            case ErrorEvent error:
                hasError = true;
                model.AddMessage(new MessageRow(MessageKind.Error, error.Code is null ? error.Text : $"Error {error.Code}: {error.Text}", FindLocation(error)));
                break;
            case EndEvent end:
                completion = end;
                break;
        }
    }

    private void Restart()
    {
        if (isStarted)
        {
            model.Clear();
            results.Clear();
            planTab = null;
            planCount = 0;
        }

        isStarted = true;
    }

    private void ShowRows(IReadOnlyList<string?[]> rows)
    {
        if (table is not null)
        {
            table.AddRows(rows);
        }
        else if (results.Count < MaxTables)
        {
            table = new TableTab($"Result {results.Count + 1}", columns, rows);
            model.AddTable(table);
        }
    }

    private void CompleteTable(ResultSetEndEvent resultSetEnd)
    {
        if (table is null)
        {
            ShowRows([]);
        }

        results.Add(resultSetEnd);
        if (table is null)
        {
            return;
        }

        var name = table.Title;
        if (cutCount > 0)
        {
            Add(MessageKind.Warning, String.Create(CultureInfo.InvariantCulture, $"{name}: {cutCount:N0} {(cutCount == 1 ? "value was" : "values were")} cut. The maximum length is 'maxCellLength' in the configuration file."));
        }

        var completed = table;
        completed.Change(() => completed.Title = $"{name} ({StatusText.FormatCount(resultSetEnd)})");
    }

    private void ShowPlan(PlanEvent plan)
    {
        planCount++;
        if (planTab is null)
        {
            planTab = createPlanTab(plan);
            model.AddPlan(planTab);
        }
        else if (planCount <= MaxPlans)
        {
            planTab.Add(plan);
        }
    }

    private void ShowRejection(ErrorEvent error)
    {
        hasError = true;
        IsUpdateRequired = error.Protocol is not > ProtocolVersion.Current;
        Add(MessageKind.Error, $"The tool did not accept the request. Nothing was executed. {error.Text}");
        if (!IsUpdateRequired)
        {
            Add(MessageKind.Information, "The tool is newer than the extension. Update the extension.");
        }
    }

    public void Complete(ToolOutcome outcome)
    {
        if (results.Count > MaxTables)
        {
            Add(MessageKind.Warning, String.Create(CultureInfo.InvariantCulture, $"Only the first {MaxTables} results are shown. {results.Count - MaxTables:N0} more {(results.Count == MaxTables + 1 ? "result was" : "results were")} returned."));
        }

        if (planCount > MaxPlans)
        {
            Add(MessageKind.Warning, String.Create(CultureInfo.InvariantCulture, $"Only the first {MaxPlans} execution plans are shown. {planCount - MaxPlans:N0} more {(planCount == MaxPlans + 1 ? "plan was" : "plans were")} returned."));
        }

        if (hasError || (completion is null))
        {
            model.SelectMessages();
        }

        if ((completion is null) && outcome.IsTerminated)
        {
            Add(MessageKind.Warning, "The tool did not respond to the cancellation and was terminated.");
            if (provider == DatabaseProvider.MySql)
            {
                Add(MessageKind.Warning, "The statement may still be running on the server, and its changes may be kept.");
            }

            model.Status = StatusText.FormatTermination(connection);
            return;
        }

        if (completion is null)
        {
            Add(MessageKind.Error, String.Create(CultureInfo.InvariantCulture, $"The tool ended unexpectedly with exit code {outcome.ExitCode}.{Environment.NewLine}{outcome.ErrorOutput}").TrimEnd());
            model.Status = StatusText.FormatFailure(connection);
            return;
        }

        model.Status = StatusText.FormatEnd(completion, results, connection);
    }

    private FileLocation? FindLocation(ErrorEvent error) =>
        error.Line is { } line ? source.GetLocation(line, error.Column ?? 1) : null;

    private void Add(MessageKind kind, string text)
    {
        model.AddMessage(new MessageRow(kind, text));
    }
}
