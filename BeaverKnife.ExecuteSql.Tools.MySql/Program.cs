using BeaverKnife.ExecuteSql.Tools.Commands;

return await new CliApplication("Execute SQL files on MySQL.", Console.Out, Console.Error).RunAsync(args, CancellationToken.None).ConfigureAwait(false);
