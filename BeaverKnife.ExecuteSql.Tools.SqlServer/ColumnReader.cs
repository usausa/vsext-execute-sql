namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using System.Data.Common;
using System.Data.SqlTypes;
using System.Globalization;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;

using Microsoft.Data.SqlClient;

internal sealed class ColumnReader
{
    private const string DateFormat = "yyyy-MM-dd";

    private const string SecondFormat = "yyyy-MM-dd HH:mm:ss";

    private const string DateTimeFormat = "yyyy-MM-dd HH:mm:ss.fff";

    private const string SystemSchema = "sys.";

    private readonly Func<SqlDataReader, int, int, CellValue> read;

    private ColumnReader(ResultColumn column, Func<SqlDataReader, int, int, CellValue> read)
    {
        Column = column;
        this.read = read;
    }

    public ResultColumn Column { get; }

    public CellValue Read(SqlDataReader reader, int ordinal, int maxLength) => reader.IsDBNull(ordinal) ? default : read(reader, ordinal, maxLength);

    public static ColumnReader Create(DbColumn column)
    {
        var type = GetTypeName(column.DataTypeName!);
        var scale = column.NumericScale ?? 0;
        return type switch
        {
            "tinyint" => CreateNumber(column, type, static (reader, i) => reader.GetByte(i).ToString(CultureInfo.InvariantCulture)),
            "smallint" => CreateNumber(column, type, static (reader, i) => reader.GetInt16(i).ToString(CultureInfo.InvariantCulture)),
            "int" => CreateNumber(column, type, static (reader, i) => reader.GetInt32(i).ToString(CultureInfo.InvariantCulture)),
            "bigint" => CreateNumber(column, type, static (reader, i) => reader.GetInt64(i).ToString(CultureInfo.InvariantCulture)),
            "bit" => CreateNumber(column, type, static (reader, i) => FormatBoolean(reader.GetBoolean(i))),
            "real" => CreateNumber(column, type, static (reader, i) => reader.GetFloat(i).ToString(CultureInfo.InvariantCulture)),
            "float" => CreateNumber(column, type, static (reader, i) => reader.GetDouble(i).ToString(CultureInfo.InvariantCulture)),
            "money" or "smallmoney" => CreateNumber(column, type, static (reader, i) => reader.GetDecimal(i).ToString(CultureInfo.InvariantCulture)),
            "decimal" => CreateNumber(column, $"decimal({column.NumericPrecision},{scale})", static (reader, i) => reader.GetSqlDecimal(i).ToString()),
            "date" => CreateDate(column, type, DateFormat),
            "smalldatetime" => CreateDate(column, type, SecondFormat),
            "datetime" => CreateDate(column, type, DateTimeFormat),
            "datetime2" => CreateDate(column, $"datetime2({scale})", SecondFormat + CreateFraction(scale)),
            "datetimeoffset" => CreateOffset(column, $"datetimeoffset({scale})", $"{SecondFormat}{CreateFraction(scale)} zzz"),
            "time" => CreateTime(column, $"time({scale})", $"hh\\:mm\\:ss{(scale == 0 ? string.Empty : $"\\.{new string('f', scale)}")}"),
            "uniqueidentifier" => CreateText(column, type, static (reader, i) => FormatGuid(reader.GetGuid(i))),
            "sql_variant" => CreateText(column, type, static (reader, i) => FormatVariant(reader.GetSqlValue(i))),
            "char" or "varchar" or "nchar" or "nvarchar" => CreateText(column, FormatSize(column, type), static (reader, i) => reader.GetString(i)),
            "text" or "ntext" or "xml" or "json" or "vector" => CreateText(column, type, static (reader, i) => reader.GetString(i)),
            "binary" or "varbinary" => CreateBytes(column, FormatSize(column, type)),
            _ => CreateBytes(column, type)
        };
    }

    private static string GetTypeName(string name)
    {
        var parts = name.Split('.', 2);
        return parts.Length == 1 ? name : parts[1].StartsWith(SystemSchema, StringComparison.Ordinal) ? parts[1][SystemSchema.Length..] : parts[1];
    }

    private static ColumnReader CreateNumber(DbColumn column, string type, Func<SqlDataReader, int, string> format) =>
        Create(column, type, ColumnKind.Number, (reader, i, maxLength) => CellValue.FromText(format(reader, i), maxLength));

    private static ColumnReader CreateText(DbColumn column, string type, Func<SqlDataReader, int, string> format) =>
        Create(column, type, ColumnKind.Text, (reader, i, maxLength) => CellValue.FromText(format(reader, i), maxLength));

    private static ColumnReader Create(DbColumn column, string type, ColumnKind kind, Func<SqlDataReader, int, int, CellValue> read) =>
        new(new ResultColumn(column.ColumnName, type, kind, column.AllowDBNull), read);

    private static ColumnReader CreateDate(DbColumn column, string type, string format) =>
        CreateText(column, type, (reader, i) => reader.GetDateTime(i).ToString(format, CultureInfo.InvariantCulture));

    private static ColumnReader CreateOffset(DbColumn column, string type, string format) =>
        CreateText(column, type, (reader, i) => reader.GetDateTimeOffset(i).ToString(format, CultureInfo.InvariantCulture));

    private static ColumnReader CreateTime(DbColumn column, string type, string format) =>
        CreateText(column, type, (reader, i) => reader.GetTimeSpan(i).ToString(format, CultureInfo.InvariantCulture));

    private static ColumnReader CreateBytes(DbColumn column, string type) =>
        Create(column, type, ColumnKind.Text, static (reader, i, maxLength) =>
        {
            var value = reader.GetSqlBytes(i);
            return CellValue.FromBytes(value.Buffer.AsSpan(0, (int)value.Length), maxLength);
        });

    private static string CreateFraction(int scale) => scale == 0 ? string.Empty : $".{new string('f', scale)}";

    private static string FormatSize(DbColumn column, string type) => column.ColumnSize is null or Int32.MaxValue ? $"{type}(max)" : $"{type}({column.ColumnSize})";

    private static string FormatBoolean(bool value) => value ? "1" : "0";

    private static string FormatGuid(Guid value) => value.ToString().ToUpperInvariant();

    private static string FormatVariant(object value) => value switch
    {
        SqlString x => x.Value,
        SqlBoolean x => FormatBoolean(x.Value),
        SqlByte x => x.Value.ToString(CultureInfo.InvariantCulture),
        SqlInt16 x => x.Value.ToString(CultureInfo.InvariantCulture),
        SqlInt32 x => x.Value.ToString(CultureInfo.InvariantCulture),
        SqlInt64 x => x.Value.ToString(CultureInfo.InvariantCulture),
        SqlSingle x => x.Value.ToString(CultureInfo.InvariantCulture),
        SqlDouble x => x.Value.ToString(CultureInfo.InvariantCulture),
        SqlMoney x => x.Value.ToString(CultureInfo.InvariantCulture),
        SqlGuid x => FormatGuid(x.Value),
        SqlDateTime x => x.Value.ToString(DateTimeFormat, CultureInfo.InvariantCulture),
        SqlBinary x => $"0x{Convert.ToHexString(x.Value)}",
        DateTime x => x.ToString($"{SecondFormat}.FFFFFFF", CultureInfo.InvariantCulture),
        DateTimeOffset x => x.ToString($"{SecondFormat}.FFFFFFF zzz", CultureInfo.InvariantCulture),
        TimeSpan x => x.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString()!
    };
}
