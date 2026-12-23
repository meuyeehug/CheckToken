using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Threading;
using D = System.Collections.Generic.Dictionary<string,object>;

partial class Meter
{
    class RefreshPlan
    {
        public DateTime due, started;
        public int failures;
        public bool pending;
        public void Begin(DateTime now) { started = now; pending = false; }
        public void Changed(DateTime now)
        {
            if (failures > 0) return;
            pending = true;
            var earliest = started.AddSeconds(5);
            due = now > earliest ? now : earliest;
        }
        public void Finish(DateTime now, bool success, int seconds)
        {
            if (!success)
            {
                failures = Math.Min(5, failures + 1);
                due = now.AddSeconds(Math.Min(240, 15 << (failures - 1)));
            }
            else
            {
                failures = 0;
                if (!pending) due = now.AddSeconds(seconds);
            }
        }
    }
    static RefreshPlan[] plans = { new RefreshPlan(), new RefreshPlan(), new RefreshPlan(), new RefreshPlan() };
    static DateTime lastQuota;
    static D pendingQuota;
    static DateTime pendingAt;
    static readonly object quotaLock = new object();
    static D FromLimits(D limits)
    {
        if (limits == null || S(limits,"limit_id") != "codex") return null;
        var result = new D();
        foreach (var name in new[] {"primary","secondary"})
        {
            object value;
            if (!limits.TryGetValue(name,out value) || !(value is D)) continue;
            var src = (D)value;
            if (!src.ContainsKey("used_percent") || src["used_percent"] == null) continue;
            double used = Convert.ToDouble(src["used_percent"]);
            if (Double.IsNaN(used) || used < 0 || used > 100) continue;
            var row = new D { {"usedPercent",used} };
            if (src.ContainsKey("window_minutes") && src["window_minutes"] != null)
                row["windowDurationMins"] = Convert.ToInt32(src["window_minutes"]);
            if (src.ContainsKey("resets_at") && src["resets_at"] != null)
            {
                long reset = Convert.ToInt64(src["resets_at"]);
                if (reset > 0 && reset < 253402214400L) row["resetsAt"] = reset;
            }
            result[name] = row;
        }
        return result.Count == 0 ? null : result;
    }
    static void QueueQuota(D payload, DateTime at)
    {
        object limits;
        if (at < DateTime.UtcNow.AddMinutes(-2) || at > DateTime.UtcNow.AddSeconds(3) ||
            !payload.TryGetValue("rate_limits",out limits)) return;
        var next = FromLimits(limits as D);
        if (next == null) return;
        lock (quotaLock)
        {
            if (at <= pendingAt) return;
            pendingQuota = next;
            pendingAt = at;
        }
    }
    static void ConsumeQuota()
    {
        lock (quotaLock)
        {
            if (pendingQuota == null || pendingAt <= lastQuota || !enabled[0]) return;
            data[0] = pendingQuota;
            lastQuota = pendingAt;
            pendingQuota = null;
            stamp[0] = lastQuota.ToLocalTime().ToString("HH:mm:ss");
            plans[0].failures = 0;
            msg[0] = "연결됨";
            lastKey = null;
        }
    }
    static void UsageTick(DateTime now)
    {
        for (int i=0; i<3; i++)
            if (enabled[i] && !busy[i] && now >= plans[i].due) Refresh(i);
        if (baze && !fetching && now >= plans[3].due) RefreshCredits();
    }
    static void ObserveTransitions(int provider, List<Chat> rows)
    {
        var next = new Dictionary<string,string>();
        bool changed = false;
        foreach (var c in rows)
        {
            string previous;
            string value = c.turn + "|" + c.state;
            next[c.id] = value;
            if (c.state == "확인 중" || c.state == "열림" || c.state == "상태 미확인") continue;
            if (observed[provider].TryGetValue(c.id, out previous) ? previous != value :
                (Running(c) || c.last > DateTime.UtcNow.AddSeconds(-5))) changed = true;
        }
        observed[provider] = next;
        if (changed) plans[provider].Changed(DateTime.UtcNow);
    }
    static Dictionary<string,string>[] observed = Enumerable.Range(0,4).Select(i=>new Dictionary<string,string>()).ToArray();
    static readonly List<FileSystemWatcher> listeners = new List<FileSystemWatcher>();
    static int dirty, localDirty;
    static void Listen(string root,string filter,bool deep,bool codex)
    {
        if (!Directory.Exists(root)) return;
        try
        {
            var watcher = new FileSystemWatcher(root, filter) {
                IncludeSubdirectories = deep, NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size
            };
            FileSystemEventHandler signal = delegate {
                if (codex) Interlocked.Exchange(ref dirty, 1);
                else Interlocked.Exchange(ref localDirty, 1);
            };
            watcher.Created += signal;
            watcher.Changed += signal;
            watcher.Deleted += signal;
            watcher.Renamed += delegate { signal(null,null); };
            watcher.EnableRaisingEvents = true;
            listeners.Add(watcher);
        }
        catch (Exception) { } // The periodic scan remains available.
    }
    static void StartLive()
    {
        Listen(Path.Combine(home,"sessions"),"rollout-*.jsonl",true,true);
        Listen(home,"session_index.jsonl",false,true);
        Listen(claudeRoot,"*.jsonl",true,false);
        Listen(geminiRoot,"*.db*",false,false);
        var tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        tick.Tick += delegate {
            if (!reading && Interlocked.Exchange(ref dirty,0) != 0) Poll();
            if (!localReading && Interlocked.Exchange(ref localDirty,0) != 0) ScanLocal();
            UsageTick(DateTime.UtcNow);
        };
        tick.Start();
        w.Closed += delegate {
            tick.Stop();
            foreach (var listener in listeners) listener.Dispose();
        };
        ScanLocal();
    }
}
