namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using System.Globalization;
using System.Text;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

using Microsoft.Data.Sqlite;

using SQLitePCL;

internal sealed class SqliteSession : IDatabaseSession
{
    private static readonly string[] NumberTypes = ["INT", "REAL", "FLOA", "DOUB", "NUM", "DEC"];

    private readonly SqliteConnection connection;

    public SqliteSession(SqliteConnection connection)
    {
        this.connection = connection;
    }

    public string Server => $"SQLite {connection.ServerVersion}";

    public ValueTask DisposeAsync() => connection.DisposeAsync();

    public async Task ExecuteAsync(ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        try
        {
            var command = connection.CreateCommand();
            await using var commandScope = command.ConfigureAwait(false);
#pragma warning disable CA2100
            command.CommandText = unit.Text;
#pragma warning restore CA2100
            var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            await using var readerScope = reader.ConfigureAwait(false);
            do
            {
                if (reader.FieldCount > 0)
                {
                    await writer.WriteResultAsync(reader, ReadColumns(reader), x => ReadValue(reader, x), cancellationToken).ConfigureAwait(false);
                }
            }
            while (await reader.NextResultAsync(cancellationToken).ConfigureAwait(false));

            if (unit.Keyword is "INSERT" or "UPDATE" or "DELETE" or "REPLACE")
            {
                writer.Write(new AffectedEvent(reader.RecordsAffected, unit.Keyword));
            }
        }
        catch (SqliteException ex)
        {
            writer.Write(CreateError(unit, ex));
        }
        catch (InvalidOperationException) when (FindVariable(unit) is { } variable)
        {
            writer.Write(unit.CreateError(null, $"The parameter '{unit.Text[variable.Start..variable.End]}' has no value.", variable.Start));
        }
    }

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

    private static string? ReadValue(SqliteDataReader reader, int ordinal) => raw.sqlite3_column_type(reader.Handle, ordinal) switch
    {
        raw.SQLITE_NULL => null,
        raw.SQLITE_BLOB => $"0x{Convert.ToHexString(raw.sqlite3_column_blob(reader.Handle, ordinal))}",
        _ => reader.GetString(ordinal)
    };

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
        foreach (var token in SqlScanner.Scan(unit.Text))
        {
            if (token.Kind == SqlTokenKind.Variable)
            {
                return token;
            }
        }

        return null;
    }
}
