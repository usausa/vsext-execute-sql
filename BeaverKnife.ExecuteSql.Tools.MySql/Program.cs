using BeaverKnife.ExecuteSql.Tools.Commands;
using BeaverKnife.ExecuteSql.Tools.MySql;

using var cancellation = new ConsoleCancellation();

return await new CliApplication("Execute SQL files on MySQL.", new MySqlEngine(), CliEnvironment.CreateConsole()).RunAsync(args, cancellation.Token).ConfigureAwait(false);
