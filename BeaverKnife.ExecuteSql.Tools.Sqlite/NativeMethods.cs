namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using System.Runtime.InteropServices;

internal static partial class NativeMethods
{
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [LibraryImport("e_sqlite3", EntryPoint = "sqlite3_error_offset")]
    public static partial int GetErrorOffset(IntPtr database);
}
