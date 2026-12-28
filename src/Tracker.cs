using System;
using System.Collections.Generic;
using System.Linq;

partial class Meter
{
    static string BazeId(string path, string title)
    {
        return path.TrimEnd('/').Length == 0 ? "/|" + title : path.TrimEnd('/');
    }

    // Keep the last reliable observation separate from the short-lived display.
    class Tracker
    {
        readonly Dictionary<string, Chat> history = new Dictionary<string, Chat>();
        readonly Dictionary<string, DateTime> seen = new Dictionary<string, DateTime>();
        readonly Dictionary<string, DateTime> pushed = new Dictionary<string, DateTime>();
        public Action<Chat> Completed;
        // One response may be observed by multiple tabs, each with its own turn UUID.
        readonly Dictionary<string, DateTime> lastAlert = new Dictionary<string, DateTime>();
        readonly Queue<string> alertedTurns = new Queue<string>();
        bool AlreadyNotified(Chat c, Chat old, DateTime now)
        {
            if (c.turn != "")
            {
                if (alertedTurns.Contains(c.turn)) return true;
                alertedTurns.Enqueue(c.turn);
                if (alertedTurns.Count > 256) alertedTurns.Dequeue();
            }
            DateTime previous;
            // Allow a newly started turn, but ignore delayed duplicates with no new start.
            bool consecutive = old != null && old.state == "완료";
            if (lastAlert.TryGetValue(c.id, out previous) &&
                now - previous < TimeSpan.FromSeconds(consecutive ? 15 : 2))
                return true;
            lastAlert[c.id] = now;
            return false;
        }
        void Record(Chat c, DateTime now)
        {
            Chat old;
            bool known = history.TryGetValue(c.id, out old);
            history[c.id] = c;
            seen[c.id] = now;
            if (Completed == null || c.state != "완료") return;
            if (known && old.state == "완료" && (c.turn == "" || old.turn == c.turn)) return;
            if (((known && Running(old)) || c.turn != "") && !AlreadyNotified(c, old, now))
                Completed(c);
        }
        public void Clear() { history.Clear(); seen.Clear(); pushed.Clear(); lastAlert.Clear(); }
        public Dictionary<string, Chat> Snapshot() { return new Dictionary<string, Chat>(history); }
        public List<Chat> Merge(List<Chat> rows, DateTime scan)
        {
            foreach (var c in rows)
            {
                DateTime changed;
                if (pushed.TryGetValue(c.id, out changed) && scan < changed.AddSeconds(4))
                    continue;
                Chat old;
                if (history.TryGetValue(c.id, out old))
                {
                    // A scan of a foreground window may still show the old reply
                    // controls while a hidden tab has already reported completion.
                    if (old.turn != "" && old.state == "완료" && c.state == "응답 대기" &&
                        scan - old.last < TimeSpan.FromSeconds(35)) continue;
                    if (old.finalQuestion && c.state != "작업 중" && !Failed(c.state) && !Asking(c.state))
                    {
                        seen[c.id] = scan;
                        continue;
                    }
                    if (old.state == c.state && old.turn != "")
                    {
                        c.turn = old.turn;
                        if (c.state == "완료" && old.votes == 0) c.last = old.last;
                    }
                    if (c.state == "응답 대기" && scan - old.start > TimeSpan.FromHours(1))
                        c.state = "상태 미확인";
                    if ((old.state == "완료" || Attention(old.state)) && (c.state == "열림" || c.state == "상태 미확인")
                        && scan - old.last < TimeSpan.FromSeconds(35))
                        continue;
                }
                Record(c, scan);
            }
            return VisibleAt(DateTime.UtcNow);
        }
        public List<Chat> Push(Chat c, DateTime now)
        {
            if (Completed != null && c.turn != "" && alertedTurns.Contains(c.turn))
                return VisibleAt(now);
            Chat old;
            if (history.TryGetValue(c.id, out old))
            {
                if (c.state == old.state && c.turn == old.turn)
                    c.last = old.last;
                if (Running(old)) c.start = old.start;
                c.votes = old.votes;
                if (old.state == "완료" && old.turn == c.turn && Running(c))
                    return VisibleAt(now);
            }
            pushed[c.id] = now;
            Record(c, now);
            return VisibleAt(now);
        }
        public List<Chat> VisibleAt(DateTime now)
        {
            var result = new List<Chat>();
            foreach (string id in history.Keys.ToArray())
            {
                var age = now - seen[id];
                var c = history[id];
                if (age > TimeSpan.FromHours(1))
                {
                    history.Remove(id);
                    seen.Remove(id);
                    pushed.Remove(id);
                    lastAlert.Remove(id);
                }
                else if ((pushed.ContainsKey(id) && Running(c) && age.TotalSeconds < 65) || age.TotalSeconds < 4 || ((c.state == "완료" || Attention(c.state)) && age.TotalSeconds < 35))
                    result.Add(c);
                else if ((Running(c) || c.state == "상태 미확인") && age.TotalSeconds < 90)
                    result.Add(new Chat { id = c.id, routeId = c.routeId, title = c.title, state = "확인 중", start = c.start, last = c.last });
            }
            return result.OrderByDescending(Running).ToList();
        }
    }
}
