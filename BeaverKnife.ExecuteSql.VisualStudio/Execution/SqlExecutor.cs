namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using System.ComponentModel;
using System.Diagnostics;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.VisualStudio.Connections;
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

    private readonly ConnectionList connections;

    private readonly Lock sync = new();

    private CancellationTokenSource? cancellation;

    private int isRunning;

    private volatile bool isWindowVisible;

    private volatile bool restoresFocus;

    public SqlExecutor(OpenDocuments documents, ConnectionList connections)
    {
        this.documents = documents;
        this.connections = connections;
        connections.SaveFailed = x => ShowErrors([ConfigurationLoader.CreateError(x)]);
        Model = new ResultModel(
            connections,
            new AsyncCommand((_, context, _) =>
            {
                Start(context, false);
                return Task.CompletedTask;
            }),
            new AsyncCommand((_, _, _) =>
            {
                Cancel();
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
            var errors = new List<ExecutionError>();
            var source = await ReadSourceAsync(context, errors).ConfigureAwait(false);
            var target = source is null ? null : await FindTargetAsync(source, context, errors).ConfigureAwait(false);
            if ((target is null) && (errors.Count == 0))
            {
                return;
            }

            Model.Clear();
            var window = ShowResultsAsync(context, isFromEditor);
            if ((source is not null) && (target is not null) && (FindTool(target, errors) is { } tool))
            {
                await ExecuteAsync(context, tool, source, target).ConfigureAwait(false);
            }

            AddErrors(errors);
            await window.ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            AddErrors([new ExecutionError(ex.Message)]);
            await ShowResultsAsync(context, isFromEditor).ConfigureAwait(false);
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

    private async Task<ExecutionTarget?> FindTargetAsync(SqlSource source, IClientContext context, List<ExecutionError> errors)
    {
        if (ConfigurationLoader.Load(source.Path, errors) is not { } configuration)
        {
            return null;
        }

        connections.Show(configuration);
        var connection = configuration.Settings.FindConnection() ?? await SelectConnectionAsync(context, configuration, errors, CancellationToken.None).ConfigureAwait(false);
        return connection is null ? null : ExecutionTarget.Create(configuration, connection, errors);
    }

    private async Task<ConnectionSettings?> SelectConnectionAsync(IClientContext context, ConnectionConfiguration configuration, List<ExecutionError> errors, CancellationToken cancellationToken)
    {
        if (await ConnectionDialog.ShowAsync(context, configuration, cancellationToken).ConfigureAwait(false) is not { } connection)
        {
            return null;
        }

        if (SelectionWriter.Write(configuration.Directory, connection.Name) is { } error)
        {
            errors.Add(ConfigurationLoader.CreateError(error));
            return null;
        }

        connections.Show(configuration with { Settings = configuration.Settings with { SelectedConnection = connection.Name } });
        return connection;
    }

    private static string? FindTool(ExecutionTarget target, List<ExecutionError> errors)
    {
        var tool = ToolLocator.Find(ToolLocator.DefaultDirectory, target.Provider.CommandName);
        if (tool is null)
        {
            errors.Add(new ExecutionError($"'{target.Provider.CommandName}' was not found in '{ToolLocator.DefaultDirectory}'."));
        }

        return tool;
    }

    private async Task ExecuteAsync(IClientContext context, string tool, SqlSource source, ExecutionTarget target)
    {
        using var canceller = new CancellationTokenSource();
        var token = canceller.Token;
        var presenter = new ExecutionPresenter(Model, source, target.DisplayName);
        var client = new ToolClient(tool, presenter.Receive, (x, cancellationToken) => ConfirmPrompt.AskAsync(context, x, target.DisplayName, cancellationToken));
        var stopwatch = Stopwatch.StartNew();
        ToolOutcome outcome;
        ShowProgress();
        SetCancellation(canceller);
        try
        {
            var registration = token.Register(ShowProgress);
            await using (registration.ConfigureAwait(false))
            {
                var timer = new Timer(_ => ShowProgress(), null, StatusInterval, StatusInterval);
                await using (timer.ConfigureAwait(false))
                {
                    outcome = await client.RunAsync(target.CreateRequest(source.Text), token).ConfigureAwait(false);
                }
            }
        }
        finally
        {
            SetCancellation(null);
        }

        presenter.Complete(outcome);

        void ShowProgress() => Model.Status = StatusText.FormatRunning(stopwatch.Elapsed, target.DisplayName, token.IsCancellationRequested);
    }

    private void SetCancellation(CancellationTokenSource? value)
    {
        lock (sync)
        {
            cancellation = value;
            Model.CancelCommand.CanExecute = value is not null;
        }
    }

    public void Cancel()
    {
        lock (sync)
        {
            if (cancellation is { IsCancellationRequested: false })
            {
                Model.CancelCommand.CanExecute = false;
                _ = cancellation.CancelAsync();
            }
        }
    }

    private void AddErrors(List<ExecutionError> errors)
    {
        if (errors.Count == 0)
        {
            return;
        }

        AddMessages(errors);
        Model.Status = "Not executed";
    }

    private void AddMessages(List<ExecutionError> errors)
    {
        foreach (var error in errors)
        {
            Model.AddMessage(new MessageRow(MessageKind.Error, error.Text, error.Location));
        }
    }

    public async Task ChangeConnectionAsync(IClientContext context, CancellationToken cancellationToken)
    {
        var errors = new List<ExecutionError>();
        if (SqlSourceReader.FindEditor(context, out var error) is not { } editor)
        {
            errors.Add(new ExecutionError(error!));
        }
        else if (ConfigurationLoader.Load(editor.FilePath, errors) is { } configuration)
        {
            await SelectConnectionAsync(context, configuration, errors, cancellationToken).ConfigureAwait(false);
        }

        if (errors.Count > 0)
        {
            ShowErrors(errors);
            await ShowResultsAsync(context, true).ConfigureAwait(false);
        }
    }

    private void ShowErrors(List<ExecutionError> errors)
    {
        AddMessages(errors);
        Model.SelectMessages();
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
        if (isVisible)
        {
            RefreshConnections(context);
        }

        if (!isVisible || !restoresFocus)
        {
            return Task.CompletedTask;
        }

        restoresFocus = false;
        return EditorFocus.RestoreAsync(context, cancellationToken);
    }

    private void RefreshConnections(IClientContext context)
    {
        if (ActiveEditor.Find(context) is { IsSql: true, IsSelected: true } editor)
        {
            connections.Refresh(editor.FilePath);
        }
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
