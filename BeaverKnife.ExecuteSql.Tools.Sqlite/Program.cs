using BeaverKnife.ExecuteSql.Tools.Commands;
using BeaverKnife.ExecuteSql.Tools.Sqlite;

return await new CliApplication("Execute SQL files on SQLite.", new SqliteEngine(), CliEnvironment.CreateConsole()).RunAsync(args, CancellationToken.None).ConfigureAwait(false);
