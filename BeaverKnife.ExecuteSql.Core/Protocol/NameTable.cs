namespace BeaverKnife.ExecuteSql.Core.Protocol;

internal sealed class NameTable<T>(params (string Name, T Value)[] entries)
    where T : struct, Enum
{
    public IEnumerable<string> Names => entries.Select(static x => x.Name);

    public string GetName(T value) =>
        entries.First(x => EqualityComparer<T>.Default.Equals(x.Value, value)).Name;

    public T? Find(string name)
    {
        foreach (var (entryName, value) in entries)
        {
            if (entryName == name)
            {
                return value;
            }
        }

        return null;
    }
}
