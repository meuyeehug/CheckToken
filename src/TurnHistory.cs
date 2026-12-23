using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Linq;

partial class Meter
{
    // This optional index is independent of the foreground window. No message bodies.
    static class TurnDb
    {
        const string Lib = "winsqlite3.dll";
        [DllImport(Lib)] public static extern int sqlite3_open_v2(byte[] file, out IntPtr db, int flags, IntPtr vfs);
        [DllImport(Lib)] public static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int len, out IntPtr statement, IntPtr tail);
        [DllImport(Lib)] public static extern int sqlite3_bind_text(IntPtr statement, int i, byte[] value, int len, IntPtr destructor);
        [DllImport(Lib)] public static extern int sqlite3_step(IntPtr statement);
        [DllImport(Lib)] public static extern IntPtr sqlite3_column_text16(IntPtr statement, int i);
        [DllImport(Lib)] public static extern long sqlite3_column_int64(IntPtr statement, int i);
        [DllImport(Lib)] public static extern int sqlite3_reset(IntPtr statement);
        [DllImport(Lib)] public static extern int sqlite3_finalize(IntPtr statement);
        [DllImport(Lib)] public static extern int sqlite3_close(IntPtr db);
        public static byte[] Utf8(string s) { return Encoding.UTF8.GetBytes(s + "\0"); }
    }
    static void RefreshTurnStates(List<Chat> rows)
    {
        string fileName = Path.Combine(home, "thread_history_1.sqlite");
        if (!File.Exists(fileName)) return;
        var candidates = rows.Where(c => !c.finalQuestion && c.turn != "" &&
            (Running(c) || c.state == "상태 미확인")).ToList();
        if (candidates.Count == 0) return;
        IntPtr db = IntPtr.Zero, statement = IntPtr.Zero;
        try
        {
            if (TurnDb.sqlite3_open_v2(TurnDb.Utf8(fileName), out db, 1, IntPtr.Zero) != 0) return;
            const string sql = "SELECT status,completed_at FROM thread_turns WHERE thread_id=?1 AND turn_id=?2";
            if (TurnDb.sqlite3_prepare_v2(db, TurnDb.Utf8(sql), -1, out statement, IntPtr.Zero) != 0) return;
            foreach (var c in candidates)
            {
                TurnDb.sqlite3_reset(statement);
                if (TurnDb.sqlite3_bind_text(statement, 1, TurnDb.Utf8(c.id), -1, new IntPtr(-1)) != 0 ||
                    TurnDb.sqlite3_bind_text(statement, 2, TurnDb.Utf8(c.turn), -1, new IntPtr(-1)) != 0 ||
                    TurnDb.sqlite3_step(statement) != 100) continue;
                var status = Marshal.PtrToStringUni(TurnDb.sqlite3_column_text16(statement, 0));
                var stamp = TurnDb.sqlite3_column_int64(statement, 1);
                if (stamp <= 0 || stamp > 253402300799L) continue;
                var time = new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(stamp);
                if (time.AddSeconds(1) < c.start) continue;
                if (status == "completed") c.state = "완료";
                else if (status == "interrupted") c.state = "중단";
                else if (status == "failed") c.state = "오류";
                else continue;
                c.last = time;
            }
        }
        catch (DllNotFoundException) {}
        catch (EntryPointNotFoundException) {}
        finally
        {
            if (statement != IntPtr.Zero) TurnDb.sqlite3_finalize(statement);
            if (db != IntPtr.Zero) TurnDb.sqlite3_close(db);
        }
    }
}
