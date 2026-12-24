using BeaverKnife.ExecuteSql.Tools.Commands;

return await new CliApplication("Execute SQL files on PostgreSQL.", Console.Out, Console.Error).RunAsync(args, CancellationToken.None).ConfigureAwait(false);
