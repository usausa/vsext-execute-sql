namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using System.Buffers;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Unicode;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

using Microsoft.Data.Sqlite;

using SQLitePCL;

internal sealed class SqliteSession : IDatabaseSession
{
    private const int LockInterval = 1;

    private static readonly string[] NumberTypes = ["INT", "REAL", "FLOA", "DOUB", "NUM", "DEC"];

    private readonly SqliteConnection connection;

    private readonly int commandTimeout;

    public SqliteSession(SqliteConnection connection, int commandTimeout)
    {
        this.connection = connection;
        this.commandTimeout = commandTimeout;
    }

    public string Server => $"SQLite {connection.ServerVersion}";

    public ValueTask DisposeAsync() => connection.DisposeAsync();

    public async Task ExecuteAsync(ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        var interrupter = new SqliteInterrupter(connection.Handle!, cancellationToken);
        await using var interrupterScope = interrupter.ConfigureAwait(false);
        try
        {
            var command = connection.CreateCommand();
            await using var commandScope = command.ConfigureAwait(false);
            command.CommandTimeout = LockInterval;
#pragma warning disable CA2100
            command.CommandText = unit.Text;
#pragma warning restore CA2100
            var reader = ExecuteReader(command, writer, cancellationToken);
            await using var readerScope = reader.ConfigureAwait(false);
            do
            {
                if (reader.FieldCount > 0)
                {
                    await writer.WriteResultAsync(reader, ReadColumns(reader), (ordinal, maxLength) => ReadValue(reader, ordinal, maxLength), CancellationToken.None).ConfigureAwait(false);
                }
            }
            while (await reader.NextResultAsync(CancellationToken.None).ConfigureAwait(false));

            if (unit.Keyword is "INSERT" or "UPDATE" or "DELETE" or "REPLACE")
            {
                writer.Write(new AffectedEvent(reader.RecordsAffected, unit.Keyword));
            }
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode != raw.SQLITE_INTERRUPT)
        {
            writer.Write(CreateError(unit, ex));
        }
        catch (InvalidOperationException) when (FindVariable(unit) is { } variable)
        {
            writer.Write(unit.CreateError(null, $"The parameter '{unit.Text[variable.Start..variable.End]}' has no value.", variable.Start));
        }
    }

    public async Task<bool> RollbackAsync()
    {
        if (raw.sqlite3_get_autocommit(connection.Handle) != 0)
        {
            return false;
        }

        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(false);
        command.CommandText = "ROLLBACK";
        await command.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
        return true;
    }

    private SqliteDataReader ExecuteReader(SqliteCommand command, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        var start = Stopwatch.GetTimestamp();
        var isWaiting = false;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return command.ExecuteReader();
            }
            catch (SqliteException ex) when (CanWait(ex, Stopwatch.GetElapsedTime(start)))
            {
                if (!isWaiting)
                {
                    writer.Write(new MessageEvent(MessageSeverity.Info, "Waiting for a lock held by another process."));
                    isWaiting = true;
                }
            }
        }
    }

    private bool CanWait(SqliteException exception, TimeSpan elapsed) =>
        (exception.SqliteErrorCode == raw.SQLITE_BUSY) && (exception.SqliteExtendedErrorCode != raw.SQLITE_BUSY_SNAPSHOT) && ((commandTimeout == 0) || (elapsed.TotalSeconds < commandTimeout));

    private ResultColumn[] ReadColumns(SqliteDataReader reader)
    {
        var statement = reader.Handle!;
        var columns = new ResultColumn[reader.FieldCount];
        for (var i = 0; i < columns.Length; i++)
        {
            var declaredType = raw.sqlite3_column_decltype(statement, i).utf8_to_string();
            var valueType = raw.sqlite3_column_type(statement, i);
            columns[i] = new ResultColumn(reader.GetName(i), declaredType ?? GetTypeName(valueType), GetKind(valueType, declaredType), FindNullable(statement, i));
        }

        return columns;
    }

    private static string GetTypeName(int valueType) => valueType switch
    {
        raw.SQLITE_INTEGER => "INTEGER",
        raw.SQLITE_FLOAT => "REAL",
        raw.SQLITE_TEXT => "TEXT",
        raw.SQLITE_BLOB => "BLOB",
        _ => string.Empty
    };

    private static ColumnKind GetKind(int valueType, string? declaredType)
    {
        var isNumber = valueType switch
        {
            raw.SQLITE_INTEGER or raw.SQLITE_FLOAT => true,
            raw.SQLITE_NULL => (declaredType is not null) && NumberTypes.Any(x => declaredType.Contains(x, StringComparison.OrdinalIgnoreCase)),
            _ => false
        };
        return isNumber ? ColumnKind.Number : ColumnKind.Text;
    }

    private bool? FindNullable(sqlite3_stmt statement, int ordinal)
    {
        var column = raw.sqlite3_column_origin_name(statement, ordinal).utf8_to_string();
        if (column is null)
        {
            return null;
        }

        var database = raw.sqlite3_column_database_name(statement, ordinal).utf8_to_string();
        var table = raw.sqlite3_column_table_name(statement, ordinal).utf8_to_string();
        var result = raw.sqlite3_table_column_metadata(connection.Handle, database, table, column, out _, out _, out var isNotNull, out var isKey, out _);
        if ((result != raw.SQLITE_OK) || ((isNotNull == 0) && (isKey != 0)))
        {
            return null;
        }

        return isNotNull == 0;
    }

    private static CellValue ReadValue(SqliteDataReader reader, int ordinal, int maxLength) => raw.sqlite3_column_type(reader.Handle, ordinal) switch
    {
        raw.SQLITE_NULL => default,
        raw.SQLITE_BLOB => ReadBlob(raw.sqlite3_column_blob(reader.Handle, ordinal), maxLength),
        _ => ReadText(reader, ordinal, maxLength)
    };

    private static CellValue ReadBlob(ReadOnlySpan<byte> value, int maxLength)
    {
        var part = value[..Math.Min(value.Length, maxLength / 2)];
        var text = String.Create(2 + (2 * part.Length), part, static (buffer, source) =>
        {
            "0x".CopyTo(buffer);
            Convert.TryToHexString(source, buffer[2..], out _);
        });
        return new CellValue(text.Length > maxLength ? text[..maxLength] : text, 2 + (2L * value.Length));
    }

    private static CellValue ReadText(SqliteDataReader reader, int ordinal, int maxLength)
    {
        var size = raw.sqlite3_column_bytes(reader.Handle, ordinal);
        var value = raw.sqlite3_column_blob(reader.Handle, ordinal);
        if (size <= maxLength)
        {
            var text = Encoding.UTF8.GetString(value);
            return new CellValue(text, text.Length);
        }

        var length = Encoding.UTF8.GetCharCount(value);
        var buffer = ArrayPool<char>.Shared.Rent(Math.Min(length, maxLength));
        Utf8.ToUtf16(value, buffer.AsSpan(0, Math.Min(length, maxLength)), out _, out var written);
        var part = new string(buffer, 0, written);
        ArrayPool<char>.Shared.Return(buffer);
        return new CellValue(part, length);
    }

    private ErrorEvent CreateError(ExecutionUnit unit, SqliteException exception)
    {
        var handle = connection.Handle!;
        var code = exception.SqliteErrorCode.ToString(CultureInfo.InvariantCulture);
        var text = raw.sqlite3_errmsg(handle).utf8_to_string();
        var offset = NativeMethods.GetErrorOffset(handle.DangerousGetHandle());
        return offset < 0 ? unit.CreateError(code, text) : unit.CreateError(code, text, Encoding.UTF8.GetCharCount(Encoding.UTF8.GetBytes(unit.Text), 0, offset));
    }

    private static SqlToken? FindVariable(ExecutionUnit unit)
    {
        foreach (var token in SqlScanner.Scan(unit.Text, SqlSyntax.Sqlite))
        {
            if (token.Kind == SqlTokenKind.Variable)
            {
                return token;
            }
        }

        return null;
    }
}
