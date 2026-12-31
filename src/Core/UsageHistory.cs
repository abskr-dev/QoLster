using System.Runtime.InteropServices;

// Short-lived connections allow portable folders to be moved after shutdown.
internal static class UsageHistory
{
    public const string FileName = "history.db";
    const int Row = 100, Done = 101;
    const int ReadWrite = 2, Create = 4;
    const string Schema = """
        CREATE TABLE IF NOT EXISTS usage (
            link_id TEXT PRIMARY KEY NOT NULL,
            launches INTEGER NOT NULL CHECK (launches > 0),
            last_used_ms INTEGER NOT NULL
        )
        """;

    public static Dictionary<string, Usage> Load()
    {
        var result = new Dictionary<string, Usage>();
        if (!File.Exists(FileName)) return result;
        // 書き込み中に終了すると残るジャーナルは、読み取り専用で開くと SQLite が巻き戻せない。
        WithDatabase(ReadWrite, db =>
        {
            // 初回の保存が中断した DB には表がない。履歴なしとして扱い、次の保存で表を作る。
            bool saved = false;
            Execute(db, "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'usage'", read: _ => saved = true);
            if (!saved) return;
            Execute(db, "SELECT link_id, launches, last_used_ms FROM usage", read: stmt =>
            {
                var id = Marshal.PtrToStringUTF8(Native.sqlite3_column_text(stmt, 0));
                result.Add(id, new Usage {
                    Count = checked((int)Native.sqlite3_column_int64(stmt, 1)),
                    Last = Native.sqlite3_column_int64(stmt, 2)
                });
            });
        });
        return result;
    }

    public static void Save(string id, Usage usage, IEnumerable<string> removed)
    {
        WithDatabase(ReadWrite | Create, db =>
        {
            // Closing the connection rolls back the transaction on any error.
            Execute(db, "BEGIN IMMEDIATE");
            Execute(db, Schema);
            Execute(db, "INSERT OR REPLACE INTO usage(link_id, launches, last_used_ms) VALUES(?, ?, ?)", id, usage);
            foreach (var stale in removed)
                Execute(db, "DELETE FROM usage WHERE link_id = ?", stale);
            Execute(db, "COMMIT");
        });
    }

    static void WithDatabase(int flags, Action<IntPtr> action)
    {
        var code = Native.sqlite3_open_v2(Path.GetFullPath(FileName), out var db, flags, IntPtr.Zero);
        try
        {
            Check(code);
            action(db);
        }
        finally { if (db != IntPtr.Zero) Native.sqlite3_close(db); }
    }

    static void Check(int code)
    {
        if (code != 0) throw new IOException($"利用履歴を処理できませんでした（SQLite {code}）。");
    }

    static void Execute(IntPtr db, string sql, string id = null, Usage usage = null, Action<IntPtr> read = null)
    {
        Check(Native.sqlite3_prepare_v2(db, sql, -1, out var stmt, IntPtr.Zero));
        try
        {
            // SQLITE_TRANSIENT copies the marshalled string before the P/Invoke returns.
            if (id != null) Check(Native.sqlite3_bind_text(stmt, 1, id, -1, new IntPtr(-1)));
            if (usage != null)
            {
                Check(Native.sqlite3_bind_int64(stmt, 2, usage.Count));
                Check(Native.sqlite3_bind_int64(stmt, 3, usage.Last));
            }
            int code;
            while ((code = Native.sqlite3_step(stmt)) == Row) read?.Invoke(stmt);
            if (code != Done) Check(code);
        }
        finally { Native.sqlite3_finalize(stmt); }
    }

    static class Native
    {
        const string Lib = "winsqlite3.dll";
        [DllImport(Lib)] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string path, out IntPtr db, int flags, IntPtr vfs);
        [DllImport(Lib)] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_close(IntPtr db);
        [DllImport(Lib)] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_prepare_v2(IntPtr db, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql, int length, out IntPtr stmt, IntPtr tail);
        [DllImport(Lib)] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_bind_text(IntPtr stmt, int index, [MarshalAs(UnmanagedType.LPUTF8Str)] string value, int length, IntPtr destructor);
        [DllImport(Lib)] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_bind_int64(IntPtr stmt, int index, long value);
        [DllImport(Lib)] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_step(IntPtr stmt);
        [DllImport(Lib)] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern IntPtr sqlite3_column_text(IntPtr stmt, int index);
        [DllImport(Lib)] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern long sqlite3_column_int64(IntPtr stmt, int index);
        [DllImport(Lib)] [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_finalize(IntPtr stmt);
    }
}
