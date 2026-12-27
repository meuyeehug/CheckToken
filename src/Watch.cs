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
    static bool Asking(string state) { return state == "답변 필요" || state == "승인 필요"; }
    static bool Failed(string state) { return state == "중단" || state == "오류"; }
    static bool Attention(string state) { return Asking(state) || Failed(state); }
    static bool EndsInQuestion(string text)
    {
        return Regex.IsMatch(text ?? "", @"[?？][\s*_~]*$");
    }
    class Chat
    {
        public string id = "", turn = "", title = "", state = "";
        public int votes, candidateVotes;
        public DateTime candidateSince;
        public bool finalQuestion, internalReview;
        public string routeId = "";
        public int browserWindow;
        public bool hiddenTab;
        public bool? tabFocused;
        public DateTime start, last;
        public long size = -1;
        string questionCall = "";
        public void Accept(string line)
        {
            if (line.Length < 30 || line.Length > 2000000 ||
                (!line.Substring(0, Math.Min(180, line.Length)).Contains("\"event_msg\"") &&
                 !line.Contains("\"request_user_input") &&
                 (questionCall == "" || !line.Contains("\"function_call_output\""))))
                return;
            try
            {
                var e = new JavaScriptSerializer().Deserialize<D>(line);
                D p = (D)e["payload"];
                string type = S(p, "type"), tid = S(p, "turn_id");
                DateTime time = DateTimeOffset.Parse(S(e, "timestamp")).UtcDateTime;
                if (S(e, "type") == "response_item" && Running(this))
                {
                    string name = S(p, "name");
                    if (type == "function_call" && (name == "request_user_input_async" || name == "request_user_input"))
                    {
                        questionCall = S(p, "call_id");
                        state = "답변 필요";
                        last = time;
                    }
                    else if (type == "function_call_output" && questionCall != "" && questionCall == S(p, "call_id"))
                    {
                        if (!Regex.IsMatch(S(p, "output"), @"""accepted""\s*:\s*true"))
                        {
                            state = "작업 중";
                            questionCall = "";
                        }
                    }
                    return;
                }
                if (S(e, "type") != "event_msg") return;
                if (type == "token_count")
                {
                    QueueQuota(p,time);
                    if (state == "작업 중") last = time;
                    return;
                }
                if (type == "task_started")
                {
                    questionCall = "";
                    finalQuestion = false;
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
                    if (!Failed(state))
                    {
                        finalQuestion = EndsInQuestion(S(p, "last_agent_message"));
                        state = finalQuestion ? "답변 필요" : "완료";
                    }
                    questionCall = "";
                    return;
                }
                if (type == "turn_aborted" || type == "task_aborted")
                {
                    state = "중단";
                    return;
                }
                if (type == "task_failed" || type == "turn_failed" || type == "error")
                {
                    state = "오류";
                    return;
                }
                if (state == "완료" || state == "중단" || state == "오류")
                    return;
                if (type == "request_user_input" || type == "exec_approval_request" ||
                    type == "apply_patch_approval_request")
                {
                    state = type == "request_user_input" ? "답변 필요" : "승인 필요";
                    return;
                }

                if (type == "user_input_response" || type == "user_message" || type == "approval_response")
                {
                    questionCall = "";
                    state = "작업 중";
                    return;
                }
                if (type != "item_completed")
                    return;
                D item = (D)p["item"];
                string kind = S(item, "type");
                if (kind == "UserMessage" || (kind == "AgentMessage" && !Asking(state)))
                {
                    questionCall = "";
                    state = "작업 중";
                }
                if ((kind == "CommandExecution" || kind == "FileChange") && state == "승인 필요")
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
    static bool IsGuardian(string header)
    {
        if (String.IsNullOrEmpty(header) || !header.Contains("subagent")) return false;
        var record = new JavaScriptSerializer { MaxJsonLength = 16777216 }.Deserialize<D>(header);
        if (S(record, "type") != "session_meta") return false;
        object payload, source, agent;
        if (!record.TryGetValue("payload", out payload) || !(payload is D) ||
            !((D)payload).TryGetValue("source", out source) || !(source is D) ||
            !((D)source).TryGetValue("subagent", out agent)) return false;
        return S(agent as D, "other") == "guardian";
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
                if (known && c.internalReview) continue;
                if (!known)
                {
                    if (f.Length == 0) continue;
                    c = new Chat { id = Path.GetFileNameWithoutExtension(f.Name).Substring(28) };
                    using (var input = new FileStream(f.FullName, FileMode.Open, FileAccess.Read,
                                                       FileShare.ReadWrite | FileShare.Delete))
                    using (var reader = new StreamReader(input))
                        c.internalReview = IsGuardian(reader.ReadLine());
                    files[f.FullName] = c;
                    if (c.internalReview) continue;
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
        RefreshTurnStates(list);
        return list.OrderByDescending(x => Running(x)).ThenByDescending(x => x.last).ToList();
    }
    static bool Running(Chat c)
    {
        return c.state == "작업 중" || c.state == "응답 대기" || Asking(c.state);
    }
    static bool watch = true, recent = false, baze = false, reading = false, checking = false;
    static List<Chat> chats = new List<Chat>(), web = new List<Chat>();
    static string error = "", lastKey = "";

    static string prefs = Path.Combine(dir, "monitor.txt");
    static bool compact, listMode;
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
            listMode = a.Length > 5 && a[5] == "1";
            notifyBaze = a.Length < 7 || a[6] == "1";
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
            chatTracker.Clear();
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
            bazeGeneration++;
            bazeTracker.Clear();
            if (!chatEnabled && !enabled.Any(x => x))
                enabled[0] = true;
        }
        else if (i == 2)
            RefreshCredits();
        if (!watch)
            chats.Clear();
        if (i == 3)
            compact = !compact;
        SaveOptions();
        Menu();
        Draw();
        Save();
        Poll();
        Browser();
        CheckGeneral();
    }
    static void SaveOptions()
    {
        try
        {
            File.WriteAllLines(prefs, new[] { watch ? "1" : "0", recent ? "1" : "0", baze ? "1" : "0",
                                              compact ? "1" : "0", chatEnabled ? "1" : "0",
                                              listMode ? "1" : "0", notifyBaze ? "1" : "0" });
        }
        catch
        {
        }
    }
    static void SetLayout(bool vertical)
    {
        if (listMode == vertical) return;
        listMode = vertical;
        SaveOptions();
        Menu();
        Draw();
    }
    static void Controls(ContextMenu m)
    {
        var layout = Item(m, "대화 표시 방식", null);
        Item(layout, "한 줄 슬라이드", () => SetLayout(false)).IsChecked = !listMode;
        Item(layout, "전체 목록", () => SetLayout(true)).IsChecked = listMode;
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
            var nextChats = await Task.Run(() => Scan());
            if (watch && enabled[0]) AlertLocal(0, chats, nextChats);
            chats = nextChats;
            ConsumeQuota();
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
        for (int i=1;i<=2;i++)
            if (enabled[i])
                foreach (var c in localRows[i]) yield return c;
        if (chatEnabled)
            foreach (var c in general)
                yield return c;
        if (baze)
            foreach (var c in web)
                yield return c;
    }
    static void Redraw()
    {
        if (enabled[0] && watch) ObserveTransitions(0,chats);
        if (baze) ObserveTransitions(3,web);
        string key = String.Join("\n", Visible().Select(c => c.id + c.title + c.state + c.turn + "|" + c.votes + "|" + c.routeId)) +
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
        StartLive();
        StartBridge();
        StartGeneral();
        var tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        tick.Tick += delegate
        {
            Poll();
            ScanLocal();
        };
        tick.Start();
        Poll();
        var bt = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        bt.Tick += delegate
        {
            Browser();
        };
        bt.Start();
        Browser();
    }
}
