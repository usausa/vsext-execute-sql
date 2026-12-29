namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using System.Globalization;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

using Microsoft.Data.Sqlite;

internal sealed class SqliteEngine : IDatabaseEngine
{
    public DatabaseProvider Provider => DatabaseProvider.Sqlite;

    public SqlSyntax Syntax => SqlSyntax.Sqlite;

    public (string Singular, string Plural) UnitName => ("statement", "statements");

    public bool SupportsPlans => true;

    public IReadOnlyList<ExecutionUnit> Split(string sql) => StatementReader.Read(sql, Syntax, IsComplete);

    private static bool IsComplete(string sql, IReadOnlyList<SqlToken> tokens) =>
        !IsTrigger(sql, tokens) || ((tokens[^3].Kind == SqlTokenKind.Semicolon) && tokens[^2].IsWord(sql, "END"));

    private static bool IsTrigger(string sql, IReadOnlyList<SqlToken> tokens)
    {
        var index = 0;
        while (tokens[index].IsWord(sql, "EXPLAIN") || tokens[index].IsWord(sql, "QUERY") || tokens[index].IsWord(sql, "PLAN"))
        {
            index++;
        }

        if (!tokens[index].IsWord(sql, "CREATE"))
        {
            return false;
        }

        do
        {
            index++;
        }
        while (tokens[index].IsWord(sql, "TEMP") || tokens[index].IsWord(sql, "TEMPORARY"));

        return tokens[index].IsWord(sql, "TRIGGER");
    }

    public IReadOnlyList<StatementChange> FindChanges(ExecutionUnit unit) => SqliteChangeFinder.Find(unit) is { } change ? [change] : [];

    public DatabaseTarget GetTarget(string connectionString) => new(ConnectionStringReader.Read<SqliteConnectionStringBuilder>(connectionString).DataSource, null);

    public async Task<IDatabaseSession> OpenAsync(string connectionString, IReadOnlyList<ExecutionUnit> units, SessionOptions options, CancellationToken cancellationToken)
    {
        var builder = ConnectionStringReader.Read<SqliteConnectionStringBuilder>(connectionString);
        builder.Pooling = false;
        if (!builder.ShouldSerialize("Mode"))
        {
            builder.Mode = SqliteOpenMode.ReadWrite;
        }

        var connection = new SqliteConnection(builder.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (SqliteException ex)
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw new ConnectionException(ex.SqliteErrorCode.ToString(CultureInfo.InvariantCulture), $"Cannot open '{GetFullPath(builder.DataSource)}'.", ex);
        }

        return new SqliteSession(connection, options);
    }

    private static string GetFullPath(string dataSource) =>
        dataSource.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ? dataSource : Path.GetFullPath(dataSource);
}
