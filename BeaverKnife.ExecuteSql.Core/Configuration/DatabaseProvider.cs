namespace BeaverKnife.ExecuteSql.Core.Configuration;

public sealed class DatabaseProvider
{
    public static DatabaseProvider Sqlite { get; } = new("sqlite", "execute-sql-sqlite");

    public static DatabaseProvider SqlServer { get; } = new("sqlserver", "execute-sql-sqlserver");

    public static DatabaseProvider Postgres { get; } = new("postgres", "execute-sql-postgres");

    public static DatabaseProvider MySql { get; } = new("mysql", "execute-sql-mysql");

    public static IReadOnlyList<DatabaseProvider> All { get; } = [Sqlite, SqlServer, Postgres, MySql];

    private DatabaseProvider(string name, string commandName)
    {
        Name = name;
        CommandName = commandName;
    }

    public string Name { get; }

    public string CommandName { get; }

    public static DatabaseProvider? Find(string name) => All.FirstOrDefault(x => x.Name == name);

    public override string ToString() => Name;
}
