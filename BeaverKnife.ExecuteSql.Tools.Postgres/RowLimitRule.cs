namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

using Npgsql;

internal sealed class RowLimitRule
{
    private readonly NpgsqlDataSource dataSource;

    private readonly NpgsqlConnection connection;

    private bool isInTransaction;

    public RowLimitRule(NpgsqlDataSource dataSource, NpgsqlConnection connection)
    {
        this.dataSource = dataSource;
        this.connection = connection;
    }

    public void Track(string sql, IReadOnlyList<SqlToken> tokens) => isInTransaction = IsInTransaction(sql, tokens, isInTransaction);

    internal static bool IsInTransaction(string sql, IReadOnlyList<SqlToken> tokens, bool current)
    {
        if (IsAny(sql, tokens, 0, "BEGIN", "START"))
        {
            return true;
        }

        return current && !(IsAny(sql, tokens, 0, "COMMIT", "END", "ROLLBACK", "ABORT") && !Enumerable.Range(1, tokens.Count - 1).Any(x => IsAny(sql, tokens, x, "TO", "CHAIN", "PREPARED")));
    }

    private static bool IsAny(string sql, IReadOnlyList<SqlToken> tokens, int index, params ReadOnlySpan<string> words)
    {
        foreach (var word in words)
        {
            if (PostgresTokens.IsWord(sql, tokens, index, word))
            {
                return true;
            }
        }

        return false;
    }

    public bool CanStop(ExecutionUnit unit) => !isInTransaction && (unit.Keyword is "SELECT" or "VALUES" or "TABLE") && HasNoChange();

    private bool HasNoChange()
    {
        try
        {
            using var observer = dataSource.CreateConnection();
            observer.Open();
            using var command = observer.CreateCommand();
            command.CommandText = "SELECT state = 'active' AND backend_xid IS NULL FROM pg_catalog.pg_stat_activity WHERE pid = $1";
            command.Parameters.Add(new NpgsqlParameter<int> { TypedValue = connection.ProcessID });
            return (observer.Host == connection.Host) && (observer.Port == connection.Port) && (command.ExecuteScalar() is true);
        }
        catch (NpgsqlException)
        {
            return false;
        }
    }
}
