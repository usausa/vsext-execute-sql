namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using System.Globalization;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.VisualStudio.Documents;
using BeaverKnife.ExecuteSql.VisualStudio.Execution;

internal sealed class ExecutionPresenter
{
    private readonly ResultModel model;

    private readonly SqlSource source;

    private readonly string connection;

    private readonly List<ResultSetEndEvent> results = [];

    private EndEvent? completion;

    public ExecutionPresenter(ResultModel model, SqlSource source, string connection)
    {
        this.model = model;
        this.source = source;
        this.connection = connection;
    }

    public void Receive(ExecutionEvent value)
    {
        switch (value)
        {
            case ResultSetEndEvent resultSetEnd:
                results.Add(resultSetEnd);
                break;
            case AffectedEvent affected:
                Add(MessageKind.Information, String.Create(CultureInfo.InvariantCulture, $"({affected.Rows:N0} {(affected.Rows == 1 ? "row" : "rows")} affected)"));
                break;
            case MessageEvent message:
                Add(message.Severity == MessageSeverity.Warning ? MessageKind.Warning : MessageKind.Information, message.Text);
                break;
            case ErrorEvent error:
                model.AddMessage(new MessageRow(MessageKind.Error, error.Code is null ? error.Text : $"Error {error.Code}: {error.Text}", FindLocation(error)));
                break;
            case EndEvent end:
                completion = end;
                break;
        }
    }

    public Task<bool> ConfirmAsync(ConfirmEvent value)
    {
        Add(MessageKind.Warning, $"{String.Join(", ", value.Statements)} must be confirmed before execution. Nothing was executed.");
        return Task.FromResult(false);
    }

    public void Complete(ToolOutcome outcome)
    {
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
