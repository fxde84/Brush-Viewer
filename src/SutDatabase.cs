using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace BrushViewer
{
    // Use the Windows SQLite runtime. Never create a database or follow a material path.
    internal sealed class SutDatabase : IDisposable
    {
        private IntPtr db, statement;
        private readonly Dictionary<string, int> columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private const string Sqlite = "winsqlite3.dll";
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_open_v2(byte[] path, out IntPtr database, int flags, IntPtr vfs);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_close(IntPtr database);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_limit(IntPtr database, int category, int value);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int sqlite3_prepare16_v2(IntPtr database, string sql, int length, out IntPtr query, IntPtr tail);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_step(IntPtr query);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_finalize(IntPtr query);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_column_count(IntPtr query);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr sqlite3_column_name16(IntPtr query, int index);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr sqlite3_column_text16(IntPtr query, int index);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr sqlite3_column_blob(IntPtr query, int index);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_column_bytes(IntPtr query, int index);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_column_type(IntPtr query, int index);

        internal SutDatabase(string path)
        {
            var name = Encoding.UTF8.GetBytes(Path.GetFullPath(path) + "\0");
            if (sqlite3_open_v2(name, out db, 1, IntPtr.Zero) != 0)
            {
                Dispose();
                throw Invalid();
            }
            sqlite3_limit(db, 0, 128 * 1024 * 1024); // SQLITE_LIMIT_LENGTH
        }

        internal static InvalidDataException Invalid() { return new InvalidDataException(AppText.Get("SutInvalid")); }

        internal void Query(string sql)
        {
            Finish();
            if (sqlite3_prepare16_v2(db, sql, -1, out statement, IntPtr.Zero) != 0) throw Invalid();
            for (int i = 0; i < sqlite3_column_count(statement); i++)
                columns[Marshal.PtrToStringUni(sqlite3_column_name16(statement, i))] = i;
        }

        internal bool Next()
        {
            int result = sqlite3_step(statement);
            if (result == 101) return false;
            if (result != 100) throw Invalid();
            return true;
        }

        internal string Text(string name)
        {
            int index;
            if (!columns.TryGetValue(name, out index)) return null;
            if (sqlite3_column_bytes(statement, index) > 16384) throw Invalid();
            return Marshal.PtrToStringUni(sqlite3_column_text16(statement, index));
        }

        internal byte[] Blob(string name, int maximum)
        {
            int index;
            if (!columns.TryGetValue(name, out index) || sqlite3_column_type(statement, index) != 4) return null;
            int length = sqlite3_column_bytes(statement, index);
            if (length > maximum) throw Invalid();
            if (length == 0) return null;
            var bytes = new byte[length];
            Marshal.Copy(sqlite3_column_blob(statement, index), bytes, 0, length);
            return bytes;
        }

        private void Finish()
        {
            if (statement != IntPtr.Zero) sqlite3_finalize(statement);
            statement = IntPtr.Zero;
            columns.Clear();
        }

        public void Dispose()
        {
            Finish();
            if (db != IntPtr.Zero) sqlite3_close(db);
            db = IntPtr.Zero;
        }
    }
}
