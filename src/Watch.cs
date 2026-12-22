using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.Windows.Automation;
using D = System.Collections.Generic.Dictionary<string, object>;
partial class Meter
{
    static string home = Environment.GetEnvironmentVariable("CODEX_HOME") ??
                         Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");
    static string S(D o, string k)
    {
        return o != null && o.ContainsKey(k) ? Convert.ToString(o[k]) : "";
    }
    static string Short(string s)
    {
        s = Regex.Replace(s ?? "",
                          @"(?is)<(heartbeat|environment_context|instructions|automation|system-reminder|app-" +
                          @"context|command_sessions|collaboration_mode)\b[^>]*>.*?</\1\s*>",
                          " ");
        if (Regex.IsMatch(s, @"(?i)^\s*(<heartbeat|<automation|<environment_context|<instructions|# " +
                             @"AGENTS\.md|::automation-|::inbox-|<turn_aborted)"))
            return "";
        s = Regex.Replace(s, @"(?is)<[a-z_]+(?:\s[^>]*)?>|</[a-z_]+>|::[a-z-]+\{[^}]*\}", " ");
        s = Regex.Replace(s, @"(?im)^# Files mentioned by the user:.*?^## My request:\s*", " ",
                          RegexOptions.Singleline);
        s = Regex.Replace(s ?? "", @"\[(.*?)\]\([^)]*\)", "$1");
        s = Regex.Replace(s, @"https?://\S+|[a-zA-Z0-9_-]{32,}", "…");
        s = Regex.Replace(s, @"[\s#*|>\x60]+", " ").Trim();
        var m = Regex.Match(s, @"^.{8,105}?[.!?。](?=\s|$)");
        return m.Success ? m.Value : s.Length > 110 ? s.Substring(0, 109) + "…" : s;
    }
    class Chat
    {
        public string id = "", turn = "", title = "", state = "";
        public int votes;
        public DateTime start, last;
        public long size = -1;
        public void Accept(string line)
        {
            if (line.Length < 30 || line.Length > 2000000 ||
                !line.Substring(0, Math.Min(180, line.Length)).Contains("\"event_msg\""))
                return;
            try
            {
                var e = new JavaScriptSerializer().Deserialize<D>(line);
                if (S(e, "type") != "event_msg")
                    return;
                D p = (D)e["payload"];
                string type = S(p, "type"), tid = S(p, "turn_id");
                DateTime time = DateTimeOffset.Parse(S(e, "timestamp")).UtcDateTime;
                if (type == "task_started")
                {
                    turn = tid;
                    start = last = time;
                    state = "작업 중";
                    return;
                }
                if (state == "" || tid != "" && tid != turn)
                    return;
                last = time;
                if (type == "task_complete")
                {
                    state = "완료";
                    return;
                }
                if (type == "turn_aborted" || type == "task_aborted")
                {
                    state = "중단";
                    return;
                }
                if (type == "task_failed" || type == "turn_failed")
                {
                    state = "오류";
                    return;
                }
                if (state == "완료" || state == "중단" || state == "오류")
                    return;
                if (type == "request_user_input" || type == "exec_approval_request" ||
                    type == "apply_patch_approval_request")
                {
                    state = "응답 대기";
                    return;
                }

                if (type != "item_completed")
                    return;
                D item = (D)p["item"];
                string kind = S(item, "type");
                if (kind == "UserMessage" || kind == "AgentMessage")
                {

                    state = "작업 중";
                }
                if (kind == "CommandExecution" && state == "응답 대기")
                    state = "작업 중";
            }
            catch
            {
            }
        }
        public Chat Copy()
        {
            return (Chat)MemberwiseClone();
        }
    }
    static Dictionary<string, Chat> files = new Dictionary<string, Chat>();
    static Dictionary<string, string> titles = new Dictionary<string, string>();
    static long indexSize = -1;
    static void UpdateFile(string path, Chat c, long length)
    {
        using (var f =
                   new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            long offset = c.size < 0 || length < c.size ? Math.Max(0, length - 262144) : c.size;
            if (offset > 0 && offset == c.size)
            {
                f.Position = offset - 1;
                if (f.ReadByte() != 10)
                    offset = Math.Max(0, offset - 262144);
            }
            for (;;)
            {
                f.Position = offset;
                using (var reader = new StreamReader(f, Encoding.UTF8, true, 16384, true))
                {
                    if (offset > 0 && offset != c.size)
                        reader.ReadLine();
                    string l;
                    while ((l = reader.ReadLine()) != null)
                        c.Accept(l);
                }
                if (c.state != "" || offset == 0 || length - offset >= 16777216)
                    break;
                offset = Math.Max(0, length - 4 * (length - offset));
            }
            c.size = f.Position;
        }
    }
    static List<Chat> Scan()
    {
        var now = DateTime.UtcNow;
        var index = Path.Combine(home, "session_index.jsonl");
        try
        {
            var info = new FileInfo(index);
            if (info.Exists && info.Length != indexSize)
            {
                using (var f = new FileStream(index, FileMode.Open, FileAccess.Read,
                                              FileShare.ReadWrite |
                                                  FileShare.Delete)) using (var rd = new StreamReader(f))
                {
                    string line;
                    while ((line = rd.ReadLine()) != null)
                        try
                        {
                            D r = new JavaScriptSerializer().Deserialize<D>(line);
                            titles[S(r, "id")] = Short(S(r, "thread_name"));
                        }
                        catch
                        {
                        }
                    indexSize = info.Length;
                }
            }
        }
        catch
        {
        }
        var root = new DirectoryInfo(Path.Combine(home, "sessions"));
        var list = new List<Chat>();
        foreach (var f in root.EnumerateFiles("rollout-*.jsonl", SearchOption.AllDirectories))
            try
            {
                Chat c;
                bool known = files.TryGetValue(f.FullName, out c);
                if (!known)
                {
                    c = new Chat { id = Path.GetFileNameWithoutExtension(f.Name).Substring(28) };
                    files[f.FullName] = c;
                    if (f.LastWriteTimeUtc < now.AddDays(-1))
                    {
                        using (var tail = new FileStream(f.FullName, FileMode.Open, FileAccess.Read,
                                                         FileShare.ReadWrite | FileShare.Delete))
                        {
                            tail.Position = Math.Max(0, tail.Length - 8192);
                            using (var reader = new StreamReader(tail))
                            {
                                string end = reader.ReadToEnd();
                                if (!end.Contains(now.ToString("yyyy-MM-dd") + "T") &&
                                    !end.Contains(now.AddDays(-1).ToString("yyyy-MM-dd") + "T"))
                                {
                                    c.size = f.Length;
                                    continue;
                                }
                            }
                        }
                    }
                }
                if (f.Length != c.size)
                {
                    if (c.state == "" || f.Length < c.size)
                    {
                        c = new Chat { id = c.id };
                        files[f.FullName] = c;
                    }
                    UpdateFile(f.FullName, c, f.Length);
                }
                if (c.state == "" || c.last < now.AddHours(-24))
                    continue;
                var row = c.Copy();
                row.title = titles.ContainsKey(c.id) ? titles[c.id] : "";
                if (row.title == "")
                    row.title = "Codex · " + c.id.Substring(Math.Max(0, c.id.Length - 6));

                if (row.state == "작업 중" && row.last < now.AddMinutes(-12))
                    row.state = "상태 미확인";
                list.Add(row);
            }
            catch
            {
            }
        return list.OrderByDescending(x => Running(x)).ThenByDescending(x => x.last).ToList();
    }
    static bool Running(Chat c)
    {
        return c.state == "작업 중" || c.state == "응답 대기";
    }
    static bool watch = true, recent = false, baze = false, reading = false, checking = false;
    static List<Chat> chats = new List<Chat>(), web = new List<Chat>();
    static string error = "", lastKey = "";

    static string prefs = Path.Combine(dir, "monitor.txt");
    static bool compact;
    static void Options()
    {
        try
        {
            var a = File.ReadAllLines(prefs);
            watch = a[0] == "1";
            recent = a[1] == "1";
            baze = a[2] == "1";
            compact = a.Length > 3 && a[3] == "1";
            chatEnabled = a.Length < 5 || a[4] == "1";
        }
        catch
        {
        }
    }
    static void Toggle(int i)
    {
        if (i == 4)
        {
            chatEnabled = !chatEnabled;
            generation++;
            general.Clear();
            chatHint = "열린 대화 확인 중";
        }
        if (i == 0)
            watch = !watch;
        if (i == 1)
            recent = !recent;
        if (i == 2)
            baze = !baze;
        if (!baze)
        {
            web.Clear();
            if (!chatEnabled && !enabled.Any(x => x))
                enabled[0] = true;
        }
        else if (i == 2)
            RefreshCredits();
        if (!watch)
            chats.Clear();
        if (i == 3)
            compact = !compact;
        try
        {
            File.WriteAllLines(prefs, new[] { watch ? "1" : "0", recent ? "1" : "0", baze ? "1" : "0",
                                              compact ? "1" : "0", chatEnabled ? "1" : "0" });
        }
        catch
        {
        }
        Menu();
        Draw();
        Save();
        Poll();
        Browser();
        CheckGeneral();
    }
    static void Controls(ContextMenu m)
    {
        Item(m, "BAZE 크레딧 상세 접기", () => Toggle(3)).IsChecked = compact;
        var sub = Item(m, "대화 모니터링", null);
        Item(sub, "Codex 대화 실시간 표시", () => Toggle(0)).IsChecked = watch;
        Item(sub, "Codex 최근 24시간 포함", () => Toggle(1)).IsChecked = recent;
    }
    static async void Poll()
    {
        if (reading || !watch || !enabled[0])
            return;
        reading = true;
        try
        {
            chats = await Task.Run(() => Scan());
            error = "";
        }
        catch
        {
            error = "Codex 기록을 열 수 없어요";
        }
        reading = false;
        Redraw();
    }
    static IEnumerable<Chat> Visible()
    {
        if (watch && enabled[0])
            foreach (var c in chats)
                if (ShowChat(c))
                    yield return c;
        if (chatEnabled)
            foreach (var c in general)
                yield return c;
        if (baze)
            foreach (var c in web)
                yield return c;
    }
    static void Redraw()
    {
        string key = String.Join("\n", Visible().Select(c => c.id + c.title + c.state + c.turn + "|" + c.votes)) +
                     error + chatHint;
        if (key != lastKey)
        {
            lastKey = key;
            Draw();
        }
    }
    static void Monitor()
    {
        StartSlides();
        StartGeneral();
        var tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        tick.Tick += delegate
        {
            Poll();
        };
        tick.Start();
        Poll();
        var bt = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        bt.Tick += delegate
        {
            Browser();
        };
        bt.Start();
        Browser();
    }
}
