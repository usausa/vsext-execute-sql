using BeaverKnife.ExecuteSql.Tools.Commands;
using BeaverKnife.ExecuteSql.Tools.Sqlite;

using var cancellation = new ConsoleCancellation();

return await new CliApplication("Execute SQL files on SQLite.", new SqliteEngine(), CliEnvironment.CreateConsole()).RunAsync(args, cancellation.Token).ConfigureAwait(false);
