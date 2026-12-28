namespace BeaverKnife.ExecuteSql.Core.Configuration;

public sealed class DatabaseProvider
{
    public static DatabaseProvider Sqlite { get; } = new("sqlite", "SQLite", "execute-sql-sqlite", "BeaverKnife.ExecuteSql.Tool.Sqlite");

    public static DatabaseProvider SqlServer { get; } = new("sqlserver", "SQL Server", "execute-sql-sqlserver", "BeaverKnife.ExecuteSql.Tool.SqlServer");

    public static DatabaseProvider Postgres { get; } = new("postgres", "PostgreSQL", "execute-sql-postgres", "BeaverKnife.ExecuteSql.Tool.Postgres");

    public static DatabaseProvider MySql { get; } = new("mysql", "MySQL", "execute-sql-mysql", "BeaverKnife.ExecuteSql.Tool.MySql");

    public static IReadOnlyList<DatabaseProvider> All { get; } = [Sqlite, SqlServer, Postgres, MySql];

    private DatabaseProvider(string name, string displayName, string commandName, string packageId)
    {
        Name = name;
        DisplayName = displayName;
        CommandName = commandName;
        PackageId = packageId;
    }

    public string Name { get; }

    public string DisplayName { get; }

    public string CommandName { get; }

    public string PackageId { get; }

    public static DatabaseProvider? Find(string name) => All.FirstOrDefault(x => x.Name == name);

    public override string ToString() => Name;
}
