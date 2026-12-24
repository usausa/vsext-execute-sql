using BeaverKnife.ExecuteSql.Tools.Commands;

return await new CliApplication("Execute SQL files on SQL Server.", Console.Out, Console.Error).RunAsync(args, CancellationToken.None).ConfigureAwait(false);
