using BeaverKnife.ExecuteSql.Tools.Commands;
using BeaverKnife.ExecuteSql.Tools.Postgres;

using var cancellation = new ConsoleCancellation();

return await new CliApplication("Execute SQL files on PostgreSQL.", new PostgresEngine(), CliEnvironment.CreateConsole()).RunAsync(args, cancellation.Token).ConfigureAwait(false);
