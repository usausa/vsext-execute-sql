using BeaverKnife.ExecuteSql.Tools.Commands;

using var cancellation = new ConsoleCancellation();

return await new CliApplication("Execute SQL files on PostgreSQL.", null, CliEnvironment.CreateConsole()).RunAsync(args, cancellation.Token).ConfigureAwait(false);
