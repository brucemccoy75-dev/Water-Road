using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace WaterRoad.Server
{
    /// <summary>
    /// The smallest useful binding to the official sqlite3.dll (Assets/Plugins/x86_64).
    /// Prepared statements with ? parameters; values are long, double, string, byte[] or null.
    /// Server only: the client never opens the database.
    /// </summary>
    public sealed class Sqlite : IDisposable
    {
        const string Lib = "sqlite3";
        const int OK = 0, ROW = 100, DONE = 101;
        const int INTEGER = 1, FLOAT = 2, TEXT = 3, BLOB = 4, NULL = 5;
        static readonly IntPtr Transient = new IntPtr(-1);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_open_v2(byte[] filename, out IntPtr db, int flags, IntPtr vfs);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_close_v2(IntPtr db);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr sqlite3_errmsg(IntPtr db);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int nBytes, out IntPtr stmt, IntPtr tail);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_bind_int64(IntPtr stmt, int i, long v);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_bind_double(IntPtr stmt, int i, double v);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_bind_text(IntPtr stmt, int i, byte[] v, int n, IntPtr destructor);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_bind_blob(IntPtr stmt, int i, byte[] v, int n, IntPtr destructor);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_bind_null(IntPtr stmt, int i);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_column_count(IntPtr stmt);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_name(IntPtr stmt, int i);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_column_type(IntPtr stmt, int i);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern long sqlite3_column_int64(IntPtr stmt, int i);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern double sqlite3_column_double(IntPtr stmt, int i);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text(IntPtr stmt, int i);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_blob(IntPtr stmt, int i);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_column_bytes(IntPtr stmt, int i);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern long sqlite3_last_insert_rowid(IntPtr db);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_changes(IntPtr db);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr sqlite3_libversion();

        IntPtr db;

        public static string Version => Marshal.PtrToStringAnsi(sqlite3_libversion());

        public Sqlite(string path)
        {
            const int ReadWrite = 0x2, Create = 0x4, FullMutex = 0x10000;
            int rc = sqlite3_open_v2(Utf8(path), out db, ReadWrite | Create | FullMutex, IntPtr.Zero);
            if (rc != OK) throw new Exception($"sqlite open {path}: {Error()}");
            Execute("PRAGMA journal_mode=WAL;");
            Execute("PRAGMA foreign_keys=ON;");
        }

        public long LastInsertId => sqlite3_last_insert_rowid(db);

        /// <summary>Runs a statement; returns rows changed.</summary>
        public int Execute(string sql, params object[] args)
        {
            IntPtr stmt = Prepare(sql, args);
            try
            {
                int rc;
                while ((rc = sqlite3_step(stmt)) == ROW) { }
                if (rc != DONE) throw new Exception($"sqlite: {Error()} in {sql}");
                return sqlite3_changes(db);
            }
            finally { sqlite3_finalize(stmt); }
        }

        /// <summary>Runs a query; each row is column name -> value.</summary>
        public List<Dictionary<string, object>> Query(string sql, params object[] args)
        {
            var rows = new List<Dictionary<string, object>>();
            IntPtr stmt = Prepare(sql, args);
            try
            {
                int n = sqlite3_column_count(stmt);
                int rc;
                while ((rc = sqlite3_step(stmt)) == ROW)
                {
                    var row = new Dictionary<string, object>(n);
                    for (int i = 0; i < n; i++)
                        row[Marshal.PtrToStringAnsi(sqlite3_column_name(stmt, i))] = Column(stmt, i);
                    rows.Add(row);
                }
                if (rc != DONE) throw new Exception($"sqlite: {Error()} in {sql}");
            }
            finally { sqlite3_finalize(stmt); }
            return rows;
        }

        public void Transaction(Action body)
        {
            Execute("BEGIN;");
            try { body(); Execute("COMMIT;"); }
            catch { Execute("ROLLBACK;"); throw; }
        }

        IntPtr Prepare(string sql, object[] args)
        {
            if (sqlite3_prepare_v2(db, Utf8(sql), -1, out IntPtr stmt, IntPtr.Zero) != OK)
                throw new Exception($"sqlite: {Error()} in {sql}");
            for (int i = 0; i < args.Length; i++)
            {
                int p = i + 1;
                switch (args[i])
                {
                    case null: sqlite3_bind_null(stmt, p); break;
                    case bool b: sqlite3_bind_int64(stmt, p, b ? 1 : 0); break;
                    case int v: sqlite3_bind_int64(stmt, p, v); break;
                    case long v: sqlite3_bind_int64(stmt, p, v); break;
                    case float v: sqlite3_bind_double(stmt, p, v); break;
                    case double v: sqlite3_bind_double(stmt, p, v); break;
                    case string s: { byte[] u = Encoding.UTF8.GetBytes(s); sqlite3_bind_text(stmt, p, u, u.Length, Transient); break; }
                    case byte[] blob: sqlite3_bind_blob(stmt, p, blob, blob.Length, Transient); break;
                    default: throw new ArgumentException($"sqlite: cannot bind {args[i].GetType()}");
                }
            }
            return stmt;
        }

        static object Column(IntPtr stmt, int i)
        {
            switch (sqlite3_column_type(stmt, i))
            {
                case INTEGER: return sqlite3_column_int64(stmt, i);
                case FLOAT: return sqlite3_column_double(stmt, i);
                case TEXT:
                {
                    int len = sqlite3_column_bytes(stmt, i);
                    IntPtr p = sqlite3_column_text(stmt, i);
                    var buf = new byte[len];
                    Marshal.Copy(p, buf, 0, len);
                    return Encoding.UTF8.GetString(buf);
                }
                case BLOB:
                {
                    int len = sqlite3_column_bytes(stmt, i);
                    var buf = new byte[len];
                    if (len > 0) Marshal.Copy(sqlite3_column_blob(stmt, i), buf, 0, len);
                    return buf;
                }
                default: return null;
            }
        }

        string Error() => db == IntPtr.Zero ? "no database" : Marshal.PtrToStringAnsi(sqlite3_errmsg(db));

        static byte[] Utf8(string s)
        {
            byte[] b = Encoding.UTF8.GetBytes(s);
            Array.Resize(ref b, b.Length + 1); // NUL terminated
            return b;
        }

        public void Dispose()
        {
            if (db != IntPtr.Zero) { sqlite3_close_v2(db); db = IntPtr.Zero; }
        }
    }
}
