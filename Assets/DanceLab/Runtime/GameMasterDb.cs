using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace DanceLab.Runtime
{
    /// <summary>
    /// Minimal read only sqlite reader for the install's master.mdb, the table
    /// that describes characters, dresses and concert formations.
    /// </summary>
    public static class GameMasterDb
    {
        private const string NativeLib = "sqlite3";

        private const int SqliteOk = 0;
        private const int SqliteRow = 100;
        private const int SqliteDone = 101;
        private const int SqliteOpenReadOnly = 0x00000001;

        [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_open_v2")]
        private static extern int SqliteOpen(
            [MarshalAs(UnmanagedType.LPStr)] string filename, out IntPtr db, int flags, IntPtr vfs);

        [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_prepare_v2")]
        private static extern int SqlitePrepare(
            IntPtr db, [MarshalAs(UnmanagedType.LPStr)] string sql, int sqlLen,
            out IntPtr statement, IntPtr tail);

        [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_step")]
        private static extern int SqliteStep(IntPtr statement);

        [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_column_count")]
        private static extern int SqliteColumnCount(IntPtr statement);

        [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_column_int64")]
        private static extern long SqliteColumnInt64(IntPtr statement, int column);

        [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_column_text")]
        private static extern IntPtr SqliteColumnText(IntPtr statement, int column);

        [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_column_type")]
        private static extern int SqliteColumnType(IntPtr statement, int column);

        [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_finalize")]
        private static extern int SqliteFinalize(IntPtr statement);

        [DllImport(NativeLib, CallingConvention = CallingConvention.Cdecl, EntryPoint = "sqlite3_close")]
        private static extern int SqliteClose(IntPtr db);

        /// <summary>One result row; integer and text cells are read by column.</summary>
        public sealed class Row
        {
            private readonly long[] ints;
            private readonly string[] texts;

            public Row(long[] ints, string[] texts)
            {
                this.ints = ints;
                this.texts = texts;
            }

            public long GetInt(int column) => ints[column];

            public string GetText(int column) => texts[column];
        }

        /// <summary>An open handle to the master database.</summary>
        public sealed class Reader : IDisposable
        {
            private IntPtr handle;

            public static Reader Open(string path)
            {
                if (!File.Exists(path))
                {
                    Debug.LogWarning($"[dancelab] master database not found: {path}");
                    return null;
                }

                var rc = SqliteOpen(path, out var db, SqliteOpenReadOnly, IntPtr.Zero);
                if (rc != SqliteOk)
                {
                    Debug.LogWarning($"[dancelab] master database open failed ({rc}): {path}");
                    return null;
                }

                return new Reader { handle = db };
            }

            /// <summary>Runs one query and collects every row.</summary>
            public List<Row> Query(string sql)
            {
                var rows = new List<Row>();
                if (handle == IntPtr.Zero)
                {
                    return rows;
                }

                var rc = SqlitePrepare(handle, sql, -1, out var statement, IntPtr.Zero);
                if (rc != SqliteOk)
                {
                    Debug.LogWarning($"[dancelab] master query failed: {sql}");
                    return rows;
                }

                var columns = SqliteColumnCount(statement);
                while (true)
                {
                    rc = SqliteStep(statement);
                    if (rc == SqliteDone)
                    {
                        break;
                    }

                    if (rc != SqliteRow)
                    {
                        break;
                    }

                    var ints = new long[columns];
                    var texts = new string[columns];
                    for (var column = 0; column < columns; column++)
                    {
                        var type = SqliteColumnType(statement, column);
                        if (type == 1 || type == 2)
                        {
                            ints[column] = SqliteColumnInt64(statement, column);
                        }
                        else if (type != 5)
                        {
                            texts[column] = MarshalString(SqliteColumnText(statement, column));
                        }
                    }

                    rows.Add(new Row(ints, texts));
                }

                SqliteFinalize(statement);
                return rows;
            }

            public void Dispose()
            {
                if (handle != IntPtr.Zero)
                {
                    SqliteClose(handle);
                    handle = IntPtr.Zero;
                }
            }
        }

        private static string MarshalString(IntPtr pointer)
        {
            if (pointer == IntPtr.Zero)
            {
                return null;
            }

            var length = 0;
            while (Marshal.ReadByte(pointer, length) != 0)
            {
                length++;
            }

            var buffer = new byte[length];
            Marshal.Copy(pointer, buffer, 0, length);
            return System.Text.Encoding.UTF8.GetString(buffer);
        }
    }
}
