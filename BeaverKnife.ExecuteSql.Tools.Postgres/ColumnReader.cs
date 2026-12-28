namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using BeaverKnife.ExecuteSql.Core.Protocol;

using Npgsql;

internal static class ColumnReader
{
    private const string IntervalWithFields = "interval(65535)";

    public static ResultColumn[] Read(NpgsqlDataReader reader)
    {
        var columns = new ResultColumn[reader.FieldCount];
        for (var i = 0; i < columns.Length; i++)
        {
            var type = reader.GetPostgresType(i);
            columns[i] = new ResultColumn(reader.GetName(i), type.OID == 0 ? "unknown" : GetTypeName(reader.GetDataTypeName(i)), GetKind(type.InternalName), null);
        }

        return columns;
    }

    private static string GetTypeName(string name) => name == IntervalWithFields ? "interval" : name;

    private static ColumnKind GetKind(string typeName) =>
        typeName is "int2" or "int4" or "int8" or "float4" or "float8" or "numeric" or "money" or "oid" or "xid" or "xid8" or "cid" ? ColumnKind.Number : ColumnKind.Text;
}
