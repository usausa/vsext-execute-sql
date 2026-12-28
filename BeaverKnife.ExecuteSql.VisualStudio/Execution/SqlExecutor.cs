namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using System.ComponentModel;
using System.Diagnostics;

using BeaverKnife.ExecuteSql.VisualStudio.Documents;
using BeaverKnife.ExecuteSql.VisualStudio.Results;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.UI;
using Microsoft.VisualStudio.RpcContracts.OpenDocument;

using TextRange = Microsoft.VisualStudio.RpcContracts.Utilities.Range;

internal sealed class SqlExecutor
{
    private static readonly TimeSpan StatusInterval = TimeSpan.FromSeconds(1);

    private readonly OpenDocuments documents;

    private int isRunning;

    private volatile bool isWindowVisible;

    private volatile bool restoresFocus;

    public SqlExecutor(OpenDocuments documents)
    {
        this.documents = documents;
        Model = new ResultModel(
            new AsyncCommand((_, context, _) =>
            {
                Start(context, false);
                return Task.CompletedTask;
            }),
            new AsyncCommand((parameter, context, cancellationToken) => OpenAsync(parameter as MessageRow, context, cancellationToken)),
            new AsyncCommand((parameter, _, cancellationToken) => CopyAsync(parameter as TableTab, cancellationToken)),
            new AsyncCommand((parameter, context, cancellationToken) => ChangeVisibilityAsync(parameter is true, context, cancellationToken)));
    }

    public ResultModel Model { get; }

    public void Start(IClientContext context, bool isFromEditor)
    {
        if (Interlocked.Exchange(ref isRunning, 1) != 0)
        {
            Model.AddMessage(new MessageRow(MessageKind.Warning, "Another execution is in progress."));
            return;
        }

        _ = ExecuteAsync(context, isFromEditor);
    }

    private async Task ExecuteAsync(IClientContext context, bool isFromEditor)
    {
        try
        {
            Model.Clear();
            var window = ShowResultsAsync(context, isFromEditor);
            var errors = new List<ExecutionError>();
            if ((await ReadSourceAsync(context, errors).ConfigureAwait(false) is { } source) && (FindTarget(source, errors) is { } target) && (FindTool(target, errors) is { } tool))
            {
                await ExecuteAsync(tool, source, target).ConfigureAwait(false);
            }

            AddErrors(errors);
            await window.ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            AddErrors([new ExecutionError(ex.Message)]);
        }
        finally
        {
            Volatile.Write(ref isRunning, 0);
        }
    }

    private async Task<SqlSource?> ReadSourceAsync(IClientContext context, List<ExecutionError> errors)
    {
        var (source, error) = await SqlSourceReader.ReadAsync(documents, context).ConfigureAwait(false);
        if (error is not null)
        {
            errors.Add(new ExecutionError(error));
        }

        return source;
    }

    private static ExecutionTarget? FindTarget(SqlSource source, List<ExecutionError> errors) =>
        ExecutionTargetFinder.Find(Path.GetDirectoryName(source.Path)!, errors);

    private static string? FindTool(ExecutionTarget target, List<ExecutionError> errors)
    {
        var tool = ToolLocator.Find(ToolLocator.DefaultDirectory, target.Provider.CommandName);
        if (tool is null)
        {
            errors.Add(new ExecutionError($"'{target.Provider.CommandName}' was not found in '{ToolLocator.DefaultDirectory}'."));
        }

        return tool;
    }

    private async Task ExecuteAsync(string tool, SqlSource source, ExecutionTarget target)
    {
        var presenter = new ExecutionPresenter(Model, source, target.DisplayName);
        var client = new ToolClient(tool, presenter.Receive, presenter.ConfirmAsync);
        Model.Status = StatusText.FormatRunning(TimeSpan.Zero, target.DisplayName);
        var stopwatch = Stopwatch.StartNew();
        ToolOutcome outcome;
        var timer = new Timer(_ => Model.Status = StatusText.FormatRunning(stopwatch.Elapsed, target.DisplayName), null, StatusInterval, StatusInterval);
        await using (timer.ConfigureAwait(false))
        {
            outcome = await client.RunAsync(target.CreateRequest(source.Text)).ConfigureAwait(false);
        }

        presenter.Complete(outcome);
    }

    private void AddErrors(List<ExecutionError> errors)
    {
        if (errors.Count == 0)
        {
            return;
        }

        foreach (var error in errors)
        {
            Model.AddMessage(new MessageRow(MessageKind.Error, error.Text, error.Location));
        }

        Model.Status = "Not executed";
    }

    private Task ShowResultsAsync(IClientContext context, bool isFromEditor)
    {
        if (isWindowVisible)
        {
            return Task.CompletedTask;
        }

        restoresFocus = isFromEditor;
        return ShowWindowAsync(context, false, CancellationToken.None);
    }

    public static Task ShowWindowAsync(IClientContext context, bool activate, CancellationToken cancellationToken) =>
        context.Extensibility.Shell().ShowToolWindowAsync<ResultWindow>(activate, cancellationToken);

    private Task ChangeVisibilityAsync(bool isVisible, IClientContext context, CancellationToken cancellationToken)
    {
        isWindowVisible = isVisible;
        if (!isVisible || !restoresFocus)
        {
            return Task.CompletedTask;
        }

        restoresFocus = false;
        return EditorFocus.RestoreAsync(context, cancellationToken);
    }

    private static async Task OpenAsync(MessageRow? row, IClientContext context, CancellationToken cancellationToken)
    {
        if (row?.Location is not { } location)
        {
            return;
        }

        var range = new TextRange(location.Line - 1, location.Column - 1, location.Line - 1, location.Column - 1);
        var options = new OpenDocumentOptions(selection: range, ensureVisible: range, activate: true);
        await context.Extensibility.Documents().OpenDocumentAsync(location.ToUri(), options, cancellationToken).ConfigureAwait(false);
    }

    private async Task CopyAsync(TableTab? table, CancellationToken cancellationToken)
    {
        if (table is null)
        {
            return;
        }

        try
        {
            await Clipboard.SetTextAsync(table.CreateText(), cancellationToken).ConfigureAwait(false);
        }
        catch (Win32Exception ex)
        {
            Model.AddMessage(new MessageRow(MessageKind.Error, $"The result could not be copied. {ex.Message}"));
            Model.SelectMessages();
        }
    }
}
