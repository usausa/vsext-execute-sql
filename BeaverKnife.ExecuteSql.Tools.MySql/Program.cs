using BeaverKnife.ExecuteSql.Tools.Commands;

return await new CliApplication("Execute SQL files on MySQL.", null, CliEnvironment.CreateConsole()).RunAsync(args, CancellationToken.None).ConfigureAwait(false);
