namespace BeaverKnife.ExecuteSql.Tools.MySql;

using System.Globalization;
using System.Runtime.InteropServices;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;

using MySqlConnector;

internal sealed class ColumnReader
{
    private const int FloatingScale = 31;

    private const int TinyLength = 255;

    private const int NormalLength = 65535;

    private const int MediumLength = 16777215;

    private readonly Func<MySqlDataReader, int, int, CellValue> read;

    private ColumnReader(ResultColumn column, Func<MySqlDataReader, int, int, CellValue> read)
    {
        Column = column;
        this.read = read;
    }

    public ResultColumn Column { get; }

    public CellValue Read(MySqlDataReader reader, int ordinal, int maxLength) => reader.IsDBNull(ordinal) ? default : read(reader, ordinal, maxLength);

    public static ColumnReader Create(MySqlDbColumn column)
    {
        var size = column.ColumnSize ?? 0;
        var scale = column.NumericScale ?? 0;
        return column.ProviderType switch
        {
            MySqlDbType.Byte => CreateInteger(column, size == 1 ? "tinyint(1)" : "tinyint"),
            MySqlDbType.Int16 => CreateInteger(column, "smallint"),
            MySqlDbType.Int24 => CreateInteger(column, "mediumint"),
            MySqlDbType.Int32 => CreateInteger(column, "int"),
            MySqlDbType.Int64 => CreateInteger(column, "bigint"),
            MySqlDbType.UByte => CreateUnsigned(column, "tinyint unsigned"),
            MySqlDbType.UInt16 => CreateUnsigned(column, "smallint unsigned"),
            MySqlDbType.UInt24 => CreateUnsigned(column, "mediumint unsigned"),
            MySqlDbType.UInt32 => CreateUnsigned(column, "int unsigned"),
            MySqlDbType.UInt64 => CreateUnsigned(column, "bigint unsigned"),
            MySqlDbType.Bit => CreateUnsigned(column, $"bit({size})"),
            MySqlDbType.Decimal or MySqlDbType.NewDecimal => CreateNumber(column, $"decimal({column.NumericPrecision},{scale})", static (reader, i) => reader.GetMySqlDecimal(i).ToString()),
            MySqlDbType.Float when scale < FloatingScale => CreateFixed(column, "float", scale),
            MySqlDbType.Float => CreateNumber(column, "float", static (reader, i) => FloatText.Format(reader.GetFloat(i))),
            MySqlDbType.Double when scale < FloatingScale => CreateFixed(column, "double", scale),
            MySqlDbType.Double => CreateNumber(column, "double", static (reader, i) => FloatText.Format(reader.GetDouble(i))),
            MySqlDbType.Year => CreateNumber(column, "year", static (reader, i) => reader.GetInt32(i).ToString("0000", CultureInfo.InvariantCulture)),
            MySqlDbType.Date => CreateText(column, "date", static (reader, i) => FormatDate(reader.GetMySqlDateTime(i))),
            MySqlDbType.DateTime => CreateDateTime(column, "datetime", scale),
            MySqlDbType.Timestamp => CreateDateTime(column, "timestamp", scale),
            MySqlDbType.Time => CreateText(column, FormatScale("time", scale), (reader, i) => FormatTime(reader.GetTimeSpan(i), scale)),
            MySqlDbType.Binary => CreateBytes(column, $"binary({size})"),
            MySqlDbType.VarBinary => CreateBytes(column, $"varbinary({size})"),
            MySqlDbType.TinyBlob => CreateBytes(column, "tinyblob"),
            MySqlDbType.Blob => CreateBytes(column, $"{GetLengthPrefix(size)}blob"),
            MySqlDbType.MediumBlob => CreateBytes(column, "mediumblob"),
            MySqlDbType.LongBlob => CreateBytes(column, "longblob"),
            MySqlDbType.Geometry => CreateBytes(column, "geometry"),
            MySqlDbType.String => CreateString(column, $"char({size})"),
            MySqlDbType.VarChar => CreateString(column, $"varchar({size})"),
            MySqlDbType.Text => CreateString(column, $"{GetLengthPrefix(size)}text"),
            MySqlDbType.TinyText => CreateString(column, "tinytext"),
            MySqlDbType.MediumText => CreateString(column, "mediumtext"),
            MySqlDbType.LongText => CreateString(column, "longtext"),
            MySqlDbType.Enum => CreateString(column, "enum"),
            MySqlDbType.Set => CreateString(column, "set"),
            MySqlDbType.JSON => CreateString(column, "json"),
            MySqlDbType.Null => CreateString(column, "null"),
            MySqlDbType.Vector => CreateBytes(column, $"vector({size})", static x => MemoryMarshal.AsBytes(((ReadOnlyMemory<float>)x).Span)),
            _ => CreateString(column, column.DataTypeName!)
        };
    }

    private static ColumnReader CreateInteger(MySqlDbColumn column, string type) =>
        CreateNumber(column, type, static (reader, i) => reader.GetInt64(i).ToString(CultureInfo.InvariantCulture));

    private static ColumnReader CreateUnsigned(MySqlDbColumn column, string type) =>
        CreateNumber(column, type, static (reader, i) => reader.GetUInt64(i).ToString(CultureInfo.InvariantCulture));

    private static ColumnReader CreateFixed(MySqlDbColumn column, string type, int scale) =>
        CreateNumber(column, type, (reader, i) => FloatText.Format(reader.GetDouble(i), scale));

    private static ColumnReader CreateNumber(MySqlDbColumn column, string type, Func<MySqlDataReader, int, string> format) =>
        Create(column, type, ColumnKind.Number, format);

    private static ColumnReader CreateDateTime(MySqlDbColumn column, string type, int scale) =>
        CreateText(column, FormatScale(type, scale), (reader, i) => FormatDateTime(reader.GetMySqlDateTime(i), scale));

    private static ColumnReader CreateString(MySqlDbColumn column, string type) => CreateText(column, type, static (reader, i) => reader.GetString(i));

    private static ColumnReader CreateText(MySqlDbColumn column, string type, Func<MySqlDataReader, int, string> format) =>
        Create(column, type, ColumnKind.Text, format);

    private static ColumnReader Create(MySqlDbColumn column, string type, ColumnKind kind, Func<MySqlDataReader, int, string> format) =>
        new(new ResultColumn(column.ColumnName, type, kind, column.AllowDBNull), (reader, i, maxLength) => CellValue.FromText(format(reader, i), maxLength));

    private static ColumnReader CreateBytes(MySqlDbColumn column, string type) => CreateBytes(column, type, static x => (byte[])x);

    private static ColumnReader CreateBytes(MySqlDbColumn column, string type, Func<object, ReadOnlySpan<byte>> convert) =>
        new(new ResultColumn(column.ColumnName, type, ColumnKind.Text, column.AllowDBNull), (reader, i, maxLength) => CellValue.FromBytes(convert(reader.GetValue(i)), maxLength));

    private static string GetLengthPrefix(int size) => size switch
    {
        <= TinyLength => "tiny",
        <= NormalLength => string.Empty,
        <= MediumLength => "medium",
        _ => "long"
    };

    private static string FormatScale(string type, int scale) => scale == 0 ? type : $"{type}({scale})";

    private static string FormatDate(MySqlDateTime value) => String.Create(CultureInfo.InvariantCulture, $"{value.Year:0000}-{value.Month:00}-{value.Day:00}");

    private static string FormatDateTime(MySqlDateTime value, int scale) =>
        String.Create(CultureInfo.InvariantCulture, $"{FormatDate(value)} {value.Hour:00}:{value.Minute:00}:{value.Second:00}{FormatFraction(value.Microsecond, scale)}");

    private static string FormatTime(TimeSpan value, int scale)
    {
        var time = value.Duration();
        var sign = value < TimeSpan.Zero ? "-" : string.Empty;
        return String.Create(CultureInfo.InvariantCulture, $"{sign}{(int)time.TotalHours:00}:{time.Minutes:00}:{time.Seconds:00}{FormatFraction((time.Milliseconds * 1000) + time.Microseconds, scale)}");
    }

    private static string FormatFraction(int microseconds, int scale) =>
        scale == 0 ? string.Empty : $".{microseconds.ToString("000000", CultureInfo.InvariantCulture)[..scale]}";
}
