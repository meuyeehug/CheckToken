using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using System.Threading.Tasks;
partial class Meter
{
    static Tracker bazeTracker = new Tracker { Completed = c => NotifyChat("BAZE", c) };
    static int bazeGeneration;
    static bool BazeMenu(string title)
    {
        return Regex.IsMatch(title.Trim(), @"^(API\s*키|API\s*keys?|마이\s*페이지|My\s*Page|API Gateway|설정|Settings)$",
                             RegexOptions.IgnoreCase);
    }
    static bool BazePlaceholder(string title)
    {
        return Regex.IsMatch(title.Trim(), @"^(새\s*채팅|New Chat|BAZE|베이즈)?$", RegexOptions.IgnoreCase);
    }
    static string BazeState(bool stop, bool feedback, bool composer, Chat prev)
    {
        if (stop)
            return "작업 중";
        if (feedback && prev != null && (composer || Running(prev) || prev.state == "완료"))
            return "완료";
        if (prev != null && Running(prev))
            return "응답 대기";
        return composer ? "열림" : "상태 미확인";
    }
    static Chat BazeObservation(Chat prev, bool stop, bool feedback, bool composer, int votes, DateTime now, Signals signals)
    {
        bool waiting = prev != null && Running(prev);
        bool wasDone = prev != null && prev.state == "완료";
        bool candidate = waiting && !stop && feedback && votes > prev.votes;
        var since = candidate && prev.candidateVotes == votes && prev.candidateSince != default(DateTime)
            ? prev.candidateSince : now;
        bool confirmed = candidate && (now - since).TotalMilliseconds >= 1600 &&
                         (now - prev.start).TotalMilliseconds >= 2350;
        string state = signals.question != "" ? signals.question :
            !stop && signals.problem ? "오류" : !stop && signals.interrupted ? "중단" :
            wasDone && !stop ? "완료" :
            BazeState(stop, confirmed, composer, prev);
        if (state == "응답 대기" && waiting && prev.state == "작업 중" &&
            (now - prev.last).TotalSeconds < 5) state = "작업 중";
        var row = new Chat { state = state, last = now, votes = votes };
        if (Running(row))
        {
            row.start = waiting ? prev.start : now;
            if (waiting) row.votes = prev.votes;
            if (!stop && waiting && state == "작업 중") row.last = prev.last;
            if (candidate) { row.candidateVotes = votes; row.candidateSince = since; }
        }
        if (state == "완료" && prev != null)
        {
            row.start = prev.start;
            if (wasDone)
            {
                row.last = prev.last;
                row.votes = prev.votes;
            }
        }
        return row;
    }
    static List<Chat> ReadWeb(Dictionary<string, Chat> history)
    {
        var result = new Dictionary<string, Chat>();
        var wins = AutomationElement.RootElement.FindAll(
            TreeScope.Children, new PropertyCondition(AutomationElement.ClassNameProperty, "Chrome_WidgetWin_1"));
        foreach (AutomationElement win in wins)
            try
            {
                if (!Regex.IsMatch(win.Current.Name, @"(?i)\bBAZE\b|베이즈"))
                    continue;
                var doc = win.FindFirst(
                    TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
                if (doc == null)
                    continue;
                Uri url;
                if (!Uri.TryCreate(((ValuePattern)doc.GetCurrentPattern(ValuePattern.Pattern)).Current.Value,
                                   UriKind.Absolute, out url) ||
                    url.Scheme != "https" || url.Host != "app.baze.co")
                    continue;
                string title = Regex.Replace(doc.Current.Name, @"(?i)\s*[|\-·]\s*BAZE.*$", "").Trim();
                if (BazeMenu(title) || BazePlaceholder(title))
                    continue;
                string id = BazeId(url.AbsolutePath, title);
                Chat prev;
                history.TryGetValue(id, out prev);
                bool stop = false, composer = false, feedback = false, up = false;
                int votes = 0;
                var signals = new Signals();

                var cache = new CacheRequest();
                cache.Add(AutomationElement.NameProperty);
                cache.Add(AutomationElement.ControlTypeProperty);
                cache.AutomationElementMode = AutomationElementMode.None;
                using (cache.Activate())
                {
                    var items = doc.FindAll(
                        TreeScope.Descendants,
                        new OrCondition(
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document)));
                    foreach (AutomationElement el in items)
                    {
                        string n = (el.Cached.Name ?? "").Trim();
                        var type = el.Cached.ControlType;
                        if (type == ControlType.Document)
                            break;
                        if (type == ControlType.Edit &&
                            Regex.IsMatch(n, "무엇을|메시지|입력|질문|프롬프트|물어보"))
                        {
                            composer = true;
                            continue;
                        }

                        if (type != ControlType.Button)
                            continue;
                        signals.Note(n, "", type, false);
                        if (Regex.IsMatch(n,
                                          @"^(?:응답|생성|답변|작업|실행|출력|메시지 " +
                                          @"생성)?\s*(중지|중단|정지|멈추기|중지하기|Stop generating|Stop)$",
                                          RegexOptions.IgnoreCase))
                            stop = true;
                        if ((n == "좋아요" || n == "Like"))
                        {
                            up = true;
                        }
                        if ((n == "싫어요" || n == "Dislike") && up)
                        {
                            feedback = true;
                            signals.problem = signals.interrupted = false;
                            votes++;
                            up = false;
                        }
                    }
                }
                var now = DateTime.UtcNow;

                Chat row = BazeObservation(prev, stop, feedback, composer, votes, now, signals);
                if (row.state == "열림" || row.state == "상태 미확인") continue;
                row.id = id;
                row.browserWindow = win.Current.NativeWindowHandle;
                row.title = Short(title);
                result[id] = row;
            }
            catch
            {
            }
        return result.Values.ToList();
    }
    static async void Browser()
    {
        if (!baze || checking)
            return;
        checking = true;
        int token = bazeGeneration;
        var before = bazeTracker.Snapshot();
        var scan = DateTime.UtcNow;
        try
        {
            var r = await Task.Run(() => ReadWeb(before));
            if (baze && token == bazeGeneration)
                web = bazeTracker.Merge(r, scan);
        }
        catch
        {
            if (baze && token == bazeGeneration)
                web = bazeTracker.Merge(new List<Chat>(), scan);
        }
        checking = false;
        Redraw();
    }
}
