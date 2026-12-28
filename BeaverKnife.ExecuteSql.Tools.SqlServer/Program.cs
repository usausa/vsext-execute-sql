using BeaverKnife.ExecuteSql.Tools.Commands;
using BeaverKnife.ExecuteSql.Tools.SqlServer;

using var cancellation = new ConsoleCancellation();

return await new CliApplication("Execute SQL files on SQL Server.", new SqlServerEngine(), CliEnvironment.CreateConsole()).RunAsync(args, cancellation.Token).ConfigureAwait(false);
