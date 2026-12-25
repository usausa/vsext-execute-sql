using BeaverKnife.ExecuteSql.Tools.Commands;

return await new CliApplication("Execute SQL files on SQL Server.", null, CliEnvironment.CreateConsole()).RunAsync(args, CancellationToken.None).ConfigureAwait(false);
