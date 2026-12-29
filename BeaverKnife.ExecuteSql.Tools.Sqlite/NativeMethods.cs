namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using System.Runtime.InteropServices;

internal static partial class NativeMethods
{
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [LibraryImport("e_sqlite3", EntryPoint = "sqlite3_error_offset")]
    public static partial int GetErrorOffset(IntPtr database);

    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [LibraryImport("e_sqlite3", EntryPoint = "sqlite3_next_stmt")]
    public static partial IntPtr GetNextStatement(IntPtr database, IntPtr statement);

    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [LibraryImport("e_sqlite3", EntryPoint = "sqlite3_sql")]
    public static partial IntPtr GetSql(IntPtr statement);

    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [LibraryImport("e_sqlite3", EntryPoint = "sqlite3_stmt_status")]
    public static partial int GetStatus(IntPtr statement, int counter, int reset);
}
