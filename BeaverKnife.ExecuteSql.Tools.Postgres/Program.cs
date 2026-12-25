using BeaverKnife.ExecuteSql.Tools.Commands;

return await new CliApplication("Execute SQL files on PostgreSQL.", null, CliEnvironment.CreateConsole()).RunAsync(args, CancellationToken.None).ConfigureAwait(false);
