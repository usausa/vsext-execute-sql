# BeaverKnife.ExecuteSql

[![Visual Studio Marketplace](https://badgen.net/vs-marketplace/v/usausa.BeaverKnifeExecuteSql)](https://marketplace.visualstudio.com/items?itemName=usausa.BeaverKnifeExecuteSql)

| Database | Package | |
|---|---|---|
| SQL Server | `BeaverKnife.ExecuteSql.Tool.SqlServer` | [![NuGet](https://img.shields.io/nuget/v/BeaverKnife.ExecuteSql.Tool.SqlServer.svg)](https://www.nuget.org/packages/BeaverKnife.ExecuteSql.Tool.SqlServer) |
| PostgreSQL | `BeaverKnife.ExecuteSql.Tool.Postgres` | [![NuGet](https://img.shields.io/nuget/v/BeaverKnife.ExecuteSql.Tool.Postgres.svg)](https://www.nuget.org/packages/BeaverKnife.ExecuteSql.Tool.Postgres) |
| MySQL | `BeaverKnife.ExecuteSql.Tool.MySql` | [![NuGet](https://img.shields.io/nuget/v/BeaverKnife.ExecuteSql.Tool.MySql.svg)](https://www.nuget.org/packages/BeaverKnife.ExecuteSql.Tool.MySql) |
| SQLite | `BeaverKnife.ExecuteSql.Tool.Sqlite` | [![NuGet](https://img.shields.io/nuget/v/BeaverKnife.ExecuteSql.Tool.Sqlite.svg)](https://www.nuget.org/packages/BeaverKnife.ExecuteSql.Tool.Sqlite) |

## What is this?

Executes the open SQL file in Visual Studio 2026 with `Alt+Q`, and shows the results and the execution plan. The same SQL can be executed from the command line.  
2-way SQL is executed with its sample values.

![Results](https://raw.githubusercontent.com/usausa/vsext-execute-sql/main/docs/images/results.png)

The execution plan is shown as a tree or a graph.

![Execution plan as a tree](https://raw.githubusercontent.com/usausa/vsext-execute-sql/main/docs/images/plan-tree.png)

![Execution plan as a graph](https://raw.githubusercontent.com/usausa/vsext-execute-sql/main/docs/images/plan-graph.png)

## Visual Studio extension

For Visual Studio 2026 18.12 or later (x64 and Arm64). The .NET 10 SDK or later is required to install the tools.

1. Open a `.sql` file and press `Alt+Q`.
2. If there is no configuration file, press `Create` in the `SQL Results` window and write the connection.
3. If the tool of the database is not installed, press `Install`.

| Command | Description |
|---|---|
| `Execute SQL` (`Alt+Q`) | Execute the selected text, or the whole file |
| `Show Estimated SQL Plan` (`Alt+X`) | Show the plans without executing the SQL |
| `Execute SQL with Actual Plan` (`Shift+Alt+X`) | Execute the SQL and show the plans with the actual rows and times. Changes are kept |
| `Cancel SQL Execution` | Cancel the execution |
| `Change SQL Connection` | Select another connection |

The commands are in `Tools > SQL Execution`, and the first three are also in the context menu of the SQL editor. `View > Other Windows > SQL Results` opens the results.

- When there are two or more connections, the connection is selected at the first execution and saved in `.execute-sql.json.user`
- `UPDATE` and `DELETE` without `WHERE` are confirmed before execution
- Execution stops at the first error. Double-click an error to go to its position

| Setting | Default | Description |
|---|---|---|
| Tool folder | (empty) | Folder of the tools. `%USERPROFILE%\.dotnet\tools` when empty |
| Plan view | `Tree` | Show plans as `Tree` or `Graph` |

To change the settings, search for `Execute SQL` in `Tools > Options`. To change the shortcut, search for `ExecuteCommand` in `Tools > Options > Environment > Keyboard`.

## .NET tool

Requires the .NET 10 runtime or later.

```
dotnet tool install -g BeaverKnife.ExecuteSql.Tool.SqlServer
dotnet tool install -g BeaverKnife.ExecuteSql.Tool.Postgres
dotnet tool install -g BeaverKnife.ExecuteSql.Tool.MySql
dotnet tool install -g BeaverKnife.ExecuteSql.Tool.Sqlite
```

The commands are `execute-sql-sqlserver`, `execute-sql-postgres`, `execute-sql-mysql` and `execute-sql-sqlite`. Their options are the same.

```
execute-sql-sqlite run query.sql
execute-sql-sqlite run query.sql --connection local --format csv > result.csv
execute-sql-sqlite run query.sql --plan estimated
execute-sql-sqlite run - --connection-string "Data Source=app.db" < query.sql
```

Result:

```
 id | name  | city  | total 
----+-------+-------+-------
  1 | Alice | Tokyo | 200.5
  2 | Bob   | NULL  |  NULL
  3 | Carol | Osaka | 45.25
(3 rows)
```

Plan:

```
          operation          |         object          |   condition   
-----------------------------+-------------------------+---------------
 SELECT                      |                         | 
 ├ SCAN                      | c                       | 
 └ SEARCH (INDEX, LEFT-JOIN) | o.ix_orders_customer_id | customer_id=?
(estimated plan)
```

| Option | Description |
|---|---|
| `--connection <name>` | Connection in the configuration file. When omitted, `selectedConnection`, or the only connection of the database, is used |
| `--connection-string <value>` | Connection string to use instead of the configuration file |
| `--format <format>` | `table` (default), `csv`, `tsv`, `json` or `ndjson` |
| `--max-rows <count>` | Maximum number of rows of each result. `0` (default) for unlimited |
| `--plan <kind>` | `estimated`: show the plans without executing the SQL, `actual`: execute the SQL and show the plans. Not available with `csv` and `tsv` |
| `--continue-on-error` | Execute the remaining statements after an error |
| `--yes` | Execute without confirmation |

Results are written to stdout. Row counts, messages and errors are written to stderr, or into the JSON with `json` and `ndjson`.

| Exit code | Meaning |
|---|---|
| `0` | Success |
| `1` | SQL error |
| `2` | Error in the options, the configuration or the connection |
| `130` | Canceled |

JSON schema: [cli-result](https://github.com/usausa/vsext-execute-sql/blob/main/schemas/cli-result.schema.json) (`--format json`)

## Configuration

`.execute-sql.json` ([schema](https://github.com/usausa/vsext-execute-sql/blob/main/schemas/execute-sql.schema.json)) is searched from the folder of the SQL file to the parent folders, and the first one is used.  
Comments and trailing commas are allowed.

```json
{
  "$schema": "https://raw.githubusercontent.com/usausa/vsext-execute-sql/main/schemas/execute-sql.schema.json",
  "connections": {
    "dev": {
      "provider": "sqlserver",
      "connectionString": "Server=localhost;Database=Sample;Integrated Security=true;Trust Server Certificate=true"
    },
    "production": {
      "provider": "postgres",
      "connectionString": "Host=db.example.com;Database=sample;Username=app;Password=${env:SAMPLE_DB_PASSWORD}",
      "confirm": "changes"
    },
    "local": {
      "provider": "sqlite",
      "connectionString": "Data Source=App/app.db"
    }
  }
}
```

| Key | Default | Description |
|---|---|---|
| `connections` | `{}` | Connections by name |
| `provider` | (required) | `sqlserver`, `postgres`, `mysql` or `sqlite` |
| `connectionString` | (required) | ADO.NET connection string. `${env:NAME}` is replaced with the environment variable. Relative paths start from the folder of the configuration file |
| `confirm` | `withoutWhere` | When to confirm before execution. `withoutWhere`: `UPDATE` and `DELETE` without `WHERE`, `changes`: all SQL that can change data, `never`. The command line confirms only when this is written |
| `selectedConnection` | | Connection to use when there are two or more |
| `maxRows` | `1000` | Maximum number of rows of each result in Visual Studio (`0` for unlimited) |
| `maxCellLength` | `65535` | Maximum number of characters of each value in Visual Studio (`0` for unlimited) |
| `commandTimeout` | `0` | Seconds to wait for each command (`0` for unlimited) |

See [configuration examples](https://github.com/usausa/vsext-execute-sql/blob/main/docs/configuration-examples.md) for the connections of each database.

### Personal settings and passwords

`.execute-sql.json.user` in the same folder overrides `.execute-sql.json`. Write passwords in it, or use `${env:NAME}`. Add it to `.gitignore`.

```json
{
  "connections": {
    "dev": {
      "connectionString": "Server=localhost;Database=Sample;User ID=me;Password=\"pass;word\";Trust Server Certificate=true"
    }
  },
  "selectedConnection": "dev"
}
```

Enclose `--connection-string` in single quotes in PowerShell. In double quotes, PowerShell replaces `${env:NAME}` first, and the password can be seen from other processes.

```powershell
execute-sql-postgres run query.sql --connection-string 'Host=localhost;Database=sample;Username=app;Password=${env:SAMPLE_DB_PASSWORD}'
```

### Read-only connections

| Database | How to make |
|---|---|
| SQL Server | Use a login that has only `db_datareader`. `ApplicationIntent=ReadOnly` does not prevent changes |
| PostgreSQL | `Options=-c default_transaction_read_only=on` in the connection string. SQL can turn it off |
| MySQL | Use a user that has only `SELECT` |
| SQLite | `Mode=ReadOnly` in the connection string |

## Limitations

- In SQL Server, the statements after an error in the same batch can be executed, up to `COMMIT`. Write `SET XACT_ABORT ON` at the top of the script to stop the batch and roll back.
- Transactions that are not committed at the end are rolled back.
- `CREATE TABLE` is not executed with the estimated plan, so the plan of a statement that uses the new table is an error.
- In PostgreSQL and MySQL, the actual plan does not show the rows of the result.
- SQLite files are not created. Add `Mode=ReadWriteCreate` to the connection string to create them.
- Commands of other tools, such as `:setvar` and `\d`, are not supported. `GO` of SQL Server and `DELIMITER` of MySQL are supported.
- Files other than UTF-8 and UTF-16 with BOM are not supported, except documents open in Visual Studio.
- The shortcuts may not work when Visual Studio starts together with a `.sql` file or a solution without projects. Use the menu, or start Visual Studio first and then open the file.
- After Save As or a rename, close the file and open it again to execute it.
- On Windows, `cmd` asks `Terminate batch job (Y/N)?` after `Ctrl+C` in the command line. Either answer ends the command.
