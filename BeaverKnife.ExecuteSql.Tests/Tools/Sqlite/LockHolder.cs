namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using Microsoft.Data.Sqlite;

using SQLitePCL;

internal sealed class LockHolder : IDisposable
{
    private readonly TempDirectory directory = new();

    private readonly SqliteConnection connection;

    public LockHolder(string sql)
    {
        ConnectionString = $"Data Source={directory.Combine("a.db")}";
        connection = new SqliteConnection($"{ConnectionString};Pooling=False");
        connection.Open();
        Execute(sql);
    }

    public string ConnectionString { get; }

    public void Dispose()
    {
        connection.Dispose();
        directory.Dispose();
    }

    public void Execute(string sql)
    {
        Assert.Equal(raw.SQLITE_OK, raw.sqlite3_exec(connection.Handle, sql));
    }
}
