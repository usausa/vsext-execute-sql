namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using System.ComponentModel;
using System.Diagnostics;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.VisualStudio.Connections;
using BeaverKnife.ExecuteSql.VisualStudio.Documents;
using BeaverKnife.ExecuteSql.VisualStudio.Plans;
using BeaverKnife.ExecuteSql.VisualStudio.Resources;
using BeaverKnife.ExecuteSql.VisualStudio.Results;
using BeaverKnife.ExecuteSql.VisualStudio.Settings;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Settings;
using Microsoft.VisualStudio.Extensibility.UI;
using Microsoft.VisualStudio.RpcContracts.OpenDocument;

using TextRange = Microsoft.VisualStudio.RpcContracts.Utilities.Range;

internal sealed class SqlExecutor
{
    private static readonly TimeSpan StatusInterval = TimeSpan.FromSeconds(1);

    private readonly OpenDocuments documents;

    private readonly ConnectionList connections;

    private readonly ConfigurationLocator locator;

    private readonly ToolInstaller installer = new();

    private readonly Lock sync = new();

    private CancellationTokenSource? cancellation;

    private volatile Func<IClientContext, Task>? setup;

    private PlanMode plan;

    private int isRunning;

    private volatile bool isWindowVisible;

    private volatile bool restoresFocus;

    public SqlExecutor(OpenDocuments documents, ConnectionList connections, ConfigurationLocator locator)
    {
        this.documents = documents;
        this.connections = connections;
        this.locator = locator;
        connections.SaveFailed = x => ShowErrors([ConfigurationLoader.CreateError(x)]);
        Model = new ResultModel(
            connections,
            CreateStartCommand(PlanMode.None),
            CreateStartCommand(PlanMode.Estimated),
            CreateStartCommand(PlanMode.Actual),
            new AsyncCommand((_, _, _) =>
            {
                Cancel();
                return Task.CompletedTask;
            }),
            new AsyncCommand((_, context, _) => setup?.Invoke(context) ?? Task.CompletedTask),
            new AsyncCommand((parameter, context, cancellationToken) => OpenAsync((parameter as MessageRow)?.Location, context, cancellationToken)),
            new AsyncCommand((parameter, _, cancellationToken) => CopyAsync((parameter as TableTab)?.CreateText() ?? (parameter as PlanNote)?.CopyText, cancellationToken)),
            new AsyncCommand((parameter, context, cancellationToken) => SavePlanAsync(parameter as PlanTab, context, cancellationToken)),
            new AsyncCommand((parameter, context, cancellationToken) => ChangeVisibilityAsync(parameter is true, context, cancellationToken)));
        connections.Warned = x =>
        {
            ShowWarning(x);
            Model.SelectMessages();
        };
    }

    private AsyncCommand CreateStartCommand(PlanMode mode) => new((_, context, _) =>
    {
        Start(context, false, mode);
        return Task.CompletedTask;
    });

    public ResultModel Model { get; }

    public void Start(IClientContext context, bool isFromEditor, PlanMode mode, ToolSetup? requestedSetup = null)
    {
        if (Interlocked.Exchange(ref isRunning, 1) != 0)
        {
            Model.AddMessage(new MessageRow(MessageKind.Warning, "Another execution is in progress."));
            return;
        }

        plan = mode;
        _ = ExecuteAsync(context, isFromEditor, requestedSetup);
    }

    private async Task ExecuteAsync(IClientContext context, bool isFromEditor, ToolSetup? requestedSetup)
    {
        try
        {
            var errors = new List<ExecutionError>();
            var warnings = new List<string>();
            var source = await ReadSourceAsync(context, errors).ConfigureAwait(false);
            var target = source is null ? null : await FindTargetAsync(source, context, errors, warnings).ConfigureAwait(false);
            if ((target is null) && (errors.Count == 0))
            {
                return;
            }

            Model.Clear();
            warnings.ForEach(ShowWarning);
            var window = ShowResultsAsync(context, isFromEditor);
            if ((source is not null) && (target is not null))
            {
                await ExecuteAsync(context, source, target, requestedSetup).ConfigureAwait(false);
            }

            AddErrors(errors);
            if (warnings.Count > 0)
            {
                Model.SelectMessages();
            }

            await window.ConfigureAwait(false);
            await HandleErrorsAsync(source?.Path, context, errors).ConfigureAwait(false);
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

    private async Task<ExecutionTarget?> FindTargetAsync(SqlSource source, IClientContext context, List<ExecutionError> errors, List<string> warnings)
    {
        var directory = await locator.GetDirectoryAsync(source.Path).ConfigureAwait(false);
        if (ConfigurationLoader.Load(directory, errors) is not { } configuration)
        {
            return null;
        }

        connections.Show(configuration);
        var connection = configuration.Settings.FindConnection() ?? await SelectConnectionAsync(context, configuration, errors, warnings, CancellationToken.None).ConfigureAwait(false);
        return connection is null ? null : ExecutionTarget.Create(configuration, connection, errors);
    }

    private async Task<ConnectionSettings?> SelectConnectionAsync(IClientContext context, ConnectionConfiguration configuration, List<ExecutionError> errors, List<string> warnings, CancellationToken cancellationToken)
    {
        if (await ConnectionDialog.ShowAsync(context, configuration, cancellationToken).ConfigureAwait(false) is not { } connection)
        {
            return null;
        }

        var (error, isCreated) = SelectionSaver.Save(configuration.Directory, connection.Name);
        if (error is not null)
        {
            errors.Add(ConfigurationLoader.CreateError(error));
            return null;
        }

        if (isCreated && (await SelectionSaver.FindWarningAsync(configuration.Directory).ConfigureAwait(false) is { } text))
        {
            warnings.Add(text);
        }

        connections.Show(configuration with { Settings = configuration.Settings with { SelectedConnection = connection.Name } });
        return connection;
    }

    private async Task ExecuteAsync(IClientContext context, SqlSource source, ExecutionTarget target, ToolSetup? requestedSetup)
    {
        var folder = await context.Extensibility.Settings().ReadEffectiveValueAsync(ExecuteSqlSettings.ToolFolder, CancellationToken.None).ConfigureAwait(false);
        var newSetup = new ToolSetup(target.Provider, folder.ValueOrDefault(string.Empty), false);
        if (await PrepareToolAsync(newSetup, requestedSetup).ConfigureAwait(false) is not { } tool)
        {
            return;
        }

        var view = await context.Extensibility.Settings().ReadEffectiveValueAsync(ExecuteSqlSettings.PlanView, CancellationToken.None).ConfigureAwait(false);
        var isGraph = view.ValueOrDefault(ExecuteSqlSettings.Tree) == ExecuteSqlSettings.Graph;
        var presenter = new ExecutionPresenter(Model, source, target.Provider, target.DisplayName, x => new PlanTab(x, source.Path, isGraph, value => _ = SavePlanViewAsync(context, value)));
        var client = new ToolClient(tool, presenter.Receive, (x, cancellationToken) => ConfirmPrompt.AskAsync(context, x, target.DisplayName, cancellationToken));
        presenter.Complete(await RunAsync(x => client.RunAsync(target.CreateRequest(source.Text, plan), x), plan == PlanMode.Estimated ? "Getting the plan" : "Executing", target.DisplayName).ConfigureAwait(false));
        if (presenter.IsUpdateRequired)
        {
            OfferSetup(newSetup with { IsUpdate = true });
        }
    }

    private async Task SavePlanViewAsync(IClientContext context, bool isGraph)
    {
        try
        {
            var response = await context.Extensibility.Settings().WriteAsync(x => x.WriteSetting(ExecuteSqlSettings.PlanView, isGraph ? ExecuteSqlSettings.Graph : ExecuteSqlSettings.Tree), Strings.PlanViewChange, CancellationToken.None).ConfigureAwait(false);
            if (response.Result != SettingsWriteResponse.ResultCode.Success)
            {
                ShowWarning($"The plan view could not be saved. {response.Result}");
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ShowWarning($"The plan view could not be saved. {ex.Message}");
        }
    }

    private async Task<string?> PrepareToolAsync(ToolSetup newSetup, ToolSetup? requestedSetup)
    {
        var tool = ToolLocator.Find(newSetup.Folder, newSetup.Provider.CommandName);
        if ((requestedSetup?.Provider == newSetup.Provider) && ((tool is null) || requestedSetup.IsUpdate))
        {
            if (!await SetUpAsync(newSetup with { IsUpdate = tool is not null }).ConfigureAwait(false))
            {
                return null;
            }

            tool = ToolLocator.Find(newSetup.Folder, newSetup.Provider.CommandName);
        }

        if (tool is null)
        {
            AddErrors([new ExecutionError($"'{newSetup.Provider.CommandName}' was not found in '{ToolLocator.GetDirectory(newSetup.Folder)}'.")]);
            OfferSetup(newSetup);
        }

        return tool;
    }

    private async Task<bool> SetUpAsync(ToolSetup value)
    {
        try
        {
            if (await RunAsync(x => installer.RunAsync(value, x), value.Progress, value.Provider.PackageId).ConfigureAwait(false) is not { } error)
            {
                Model.AddMessage(new MessageRow(MessageKind.Information, value.Result));
                return true;
            }

            AddErrors([new ExecutionError(error)]);
        }
        catch (OperationCanceledException)
        {
            Model.Status = StatusText.FormatTermination(value.Provider.PackageId);
        }

        OfferSetup(value);
        return false;
    }

    private void OfferSetup(ToolSetup value)
    {
        Offer(value.Title, "KnownMonikers.Download", $"Select '{value.Title}' to run '{value.CommandLine}'.", x =>
        {
            Start(x, false, plan, value);
            return Task.CompletedTask;
        });
    }

    private void Offer(string title, string icon, string text, Func<IClientContext, Task> action)
    {
        setup = action;
        Model.AddMessage(new MessageRow(MessageKind.Information, text));
        Model.SetupIcon = icon;
        Model.SetupTitle = title;
    }

    private async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> action, string progress, string target)
    {
        using var canceller = new CancellationTokenSource();
        var token = canceller.Token;
        var stopwatch = Stopwatch.StartNew();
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
                    return await action(token).ConfigureAwait(false);
                }
            }
        }
        finally
        {
            SetCancellation(null);
        }

        void ShowProgress() => Model.Status = StatusText.FormatRunning(progress, stopwatch.Elapsed, target, token.IsCancellationRequested);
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

    private void ShowWarning(string text)
    {
        Model.AddMessage(new MessageRow(MessageKind.Warning, text));
    }

    private Task HandleErrorsAsync(string? sqlPath, IClientContext context, List<ExecutionError> errors)
    {
        if ((sqlPath is not null) && errors.Exists(static x => x.Action == ErrorAction.CreateConfiguration))
        {
            return OfferConfigurationAsync(sqlPath);
        }

        if (errors.Find(static x => x.Action == ErrorAction.OpenFile) is { } error)
        {
            restoresFocus = false;
            return OpenAsync(error.Location, context, CancellationToken.None);
        }

        return Task.CompletedTask;
    }

    private async Task OfferConfigurationAsync(string sqlPath)
    {
        if (await locator.FindNewDirectoryAsync(sqlPath).ConfigureAwait(false) is not { } directory)
        {
            Model.AddMessage(new MessageRow(MessageKind.Information, "Save the SQL file or open a solution, and execute it again to create a configuration file."));
            return;
        }

        var path = Path.Combine(directory, ConfigurationKeys.FileName);
        Offer("Create", "KnownMonikers.NewDocument", $"Select 'Create' to create '{path}'.", x => CreateConfigurationAsync(path, x));
    }

    private async Task CreateConfigurationAsync(string path, IClientContext context)
    {
        Model.Clear();
        try
        {
            await ConfigurationTemplate.WriteAsync(path).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AddErrors([new ExecutionError(ex.Message)]);
            return;
        }

        Model.AddMessage(new MessageRow(MessageKind.Information, $"'{path}' was created. Add a connection and execute the SQL again."));
        await OpenAsync(new FileLocation(path, 1, 1), context, CancellationToken.None).ConfigureAwait(false);
    }

    public async Task ChangeConnectionAsync(IClientContext context, CancellationToken cancellationToken)
    {
        var errors = new List<ExecutionError>();
        var warnings = new List<string>();
        var editor = SqlSourceReader.FindEditor(context, out var error);
        if (editor is null)
        {
            errors.Add(new ExecutionError(error!));
        }
        else if (ConfigurationLoader.Load(await locator.GetDirectoryAsync(editor.FilePath).ConfigureAwait(false), errors) is { } configuration)
        {
            await SelectConnectionAsync(context, configuration, errors, warnings, cancellationToken).ConfigureAwait(false);
        }

        if ((errors.Count > 0) || (warnings.Count > 0))
        {
            warnings.ForEach(ShowWarning);
            ShowErrors(errors);
            await ShowResultsAsync(context, true).ConfigureAwait(false);
            await HandleErrorsAsync(editor?.FilePath, context, errors).ConfigureAwait(false);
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

    private async Task ChangeVisibilityAsync(bool isVisible, IClientContext context, CancellationToken cancellationToken)
    {
        isWindowVisible = isVisible;
        if (isVisible)
        {
            await RefreshConnectionsAsync(context).ConfigureAwait(false);
        }

        if (isVisible && restoresFocus)
        {
            restoresFocus = false;
            await EditorFocus.RestoreAsync(context, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task RefreshConnectionsAsync(IClientContext context)
    {
        if (ActiveEditor.Find(context) is { IsSql: true, IsSelected: true } editor)
        {
            connections.Refresh(await locator.GetDirectoryAsync(editor.FilePath).ConfigureAwait(false));
        }
    }

    private static async Task OpenAsync(FileLocation? location, IClientContext context, CancellationToken cancellationToken)
    {
        if (location is null)
        {
            return;
        }

        var range = new TextRange(location.Line - 1, location.Column - 1, location.Line - 1, location.Column - 1);
        var options = new OpenDocumentOptions(selection: range, ensureVisible: range, activate: true);
        await context.Extensibility.Documents().OpenDocumentAsync(location.ToUri(), options, cancellationToken).ConfigureAwait(false);
    }

    private async Task CopyAsync(string? text, CancellationToken cancellationToken)
    {
        if (text is null)
        {
            return;
        }

        try
        {
            await Clipboard.SetTextAsync(text, cancellationToken).ConfigureAwait(false);
        }
        catch (Win32Exception ex)
        {
            Model.AddMessage(new MessageRow(MessageKind.Error, $"The text could not be copied. {ex.Message}"));
            Model.SelectMessages();
        }
    }

    private async Task SavePlanAsync(PlanTab? tab, IClientContext context, CancellationToken cancellationToken)
    {
        if (tab is null)
        {
            return;
        }

        var file = tab.CreateFile();
        if (await context.Extensibility.Shell().ShowSaveAsFileDialogAsync(file.Options, cancellationToken).ConfigureAwait(false) is not { } path)
        {
            return;
        }

        if (File.Exists(path) && !await OverwritePrompt.AskAsync(context, path, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            await File.WriteAllTextAsync(path, file.Text, cancellationToken).ConfigureAwait(false);
            Model.AddMessage(new MessageRow(MessageKind.Information, $"The plan was saved to '{path}'."));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Model.AddMessage(new MessageRow(MessageKind.Error, $"The plan could not be saved. {ex.Message}"));
            Model.SelectMessages();
        }
    }
}
