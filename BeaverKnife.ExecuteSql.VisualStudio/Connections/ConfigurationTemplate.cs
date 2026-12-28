namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using System.Text;

internal static class ConfigurationTemplate
{
    internal const string Content = """
        {
          "$schema": "https://raw.githubusercontent.com/usausa/vsext-execute-sql/main/schemas/execute-sql.schema.json",
          "connections": {
            // Remove the comment marks of the database to use.
            // Write passwords in '.execute-sql.json.user', or use environment variables like '${env:DB_PASSWORD}'.
            // "sqlite": {
            //   "provider": "sqlite",
            //   "connectionString": "Data Source=app.db"
            // },
            // "sqlserver": {
            //   "provider": "sqlserver",
            //   "connectionString": "Server=localhost;Database=Sample;Integrated Security=true;Trust Server Certificate=true"
            // },
            // "postgres": {
            //   "provider": "postgres",
            //   "connectionString": "Host=localhost;Database=sample;Username=app;Password=${env:DB_PASSWORD}"
            // },
            // "mysql": {
            //   "provider": "mysql",
            //   "connectionString": "Server=localhost;Database=sample;User ID=app;Password=${env:DB_PASSWORD}"
            // }
          }
        }

        """;

    public static async Task WriteAsync(string path)
    {
        var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await using (stream.ConfigureAwait(false))
        {
            await stream.WriteAsync(Encoding.UTF8.GetBytes(Content)).ConfigureAwait(false);
        }
    }
}
