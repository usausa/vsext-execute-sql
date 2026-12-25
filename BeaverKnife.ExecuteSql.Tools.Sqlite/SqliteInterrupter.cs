namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using SQLitePCL;

internal sealed class SqliteInterrupter : IAsyncDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(50);

    private readonly sqlite3 database;

    private readonly CancellationTokenRegistration registration;

    private Timer? timer;

    public SqliteInterrupter(sqlite3 database, CancellationToken cancellationToken)
    {
        this.database = database;
        registration = cancellationToken.Register(static x => ((SqliteInterrupter)x!).Start(), this);
    }

    private void Start()
    {
        timer = new Timer(_ => raw.sqlite3_interrupt(database), null, TimeSpan.Zero, Interval);
    }

    public async ValueTask DisposeAsync()
    {
        await registration.DisposeAsync().ConfigureAwait(false);
        if (timer is not null)
        {
            await timer.DisposeAsync().ConfigureAwait(false);
        }
    }
}
