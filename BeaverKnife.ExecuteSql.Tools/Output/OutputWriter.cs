namespace BeaverKnife.ExecuteSql.Tools.Output;

using System.Text;

internal static class OutputWriter
{
    public static StreamWriter Create(Stream stream) => new(stream, new UTF8Encoding(false));
}
