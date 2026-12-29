namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using System.Data;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;

using Microsoft.Data.SqlClient;

internal sealed class BatchObserver : IDisposable
{
    private const int MaxInformationClass = 10;

    private const int DatabaseChanged = 5701;

    private const int LanguageChanged = 5703;

    private readonly SqlConnection connection;

    private readonly SqlCommand command;

    private readonly ExecutionUnit unit;

    private readonly ExecutionWriter writer;

    private readonly PlanRetryRule planRetryRule;

    private SqlDataReader? resultReader;

    private int recordsAffected;

    public BatchObserver(SqlConnection connection, SqlCommand command, ExecutionUnit unit, ExecutionWriter writer, PlanRetryRule planRetryRule)
    {
        this.connection = connection;
        this.command = command;
        this.unit = unit;
        this.writer = writer;
        this.planRetryRule = planRetryRule;
        connection.InfoMessage += OnInfoMessage;
        command.StatementCompleted += OnStatementCompleted;
    }

    public bool HasResultErrors { get; private set; }

    public string? PlanRefusal { get; private set; }

    public void Dispose()
    {
        connection.InfoMessage -= OnInfoMessage;
        command.StatementCompleted -= OnStatementCompleted;
    }

    public void StartResult(SqlDataReader reader)
    {
        resultReader = reader;
        recordsAffected = reader.RecordsAffected;
        HasResultErrors = false;
    }

    public void Write(SqlErrorCollection errors)
    {
        foreach (SqlError error in errors)
        {
            if (planRetryRule.CanRetry(unit, error.Number, error.Message, writer.HasPlans))
            {
                HasResultErrors = true;
                PlanRefusal = error.Message;
            }
            else if (error.Class > MaxInformationClass)
            {
                HasResultErrors = true;
                writer.Write(BatchError.Create(unit, error.Number, error.Message, error.Procedure, error.LineNumber));
            }
            else if (error.Number is not (DatabaseChanged or LanguageChanged))
            {
                writer.Write(new MessageEvent(MessageSeverity.Info, error.Message));
            }
        }
    }

    private void OnInfoMessage(object sender, SqlInfoMessageEventArgs e)
    {
        Write(e.Errors);
    }

    private void OnStatementCompleted(object sender, StatementCompletedEventArgs e)
    {
        var isChange = (resultReader is null) || (resultReader.RecordsAffected != recordsAffected);
        if (resultReader is not null)
        {
            writer.EndResult();
            resultReader = null;
        }

        if (isChange)
        {
            writer.Write(new AffectedEvent(e.RecordCount, null));
        }
    }
}
