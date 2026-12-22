using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using System.Threading.Tasks;
partial class Meter
{
    static Dictionary<string, Chat> history = new Dictionary<string, Chat>();
    static string BazeState(bool stop, bool feedback, bool composer, Chat prev)
    {
        if (stop)
            return "작업 중";
        if (feedback && composer && prev != null && (prev.state == "작업 중" || prev.state == "완료"))
            return "완료";
        return composer ? "열림" : "상태 미확인";
    }
    static List<Chat> ReadWeb()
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
                if (title == "" || title == "BAZE")
                    continue;
                string id = url.AbsolutePath + "|" + title;
                Chat prev;
                history.TryGetValue(id, out prev);
                bool stop = false, composer = false, feedback = false, up = false;
                int votes = 0;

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
                        if (Regex.IsMatch(n,
                                          @"^(?:응답|생성|답변|작업|실행|출력|메시지 " +
                                          @"생성)?\s*(중지|중단|정지|멈추기|중지하기|Stop generating|Stop)$",
                                          RegexOptions.IgnoreCase))
                            stop = true;
                        if (!composer && n == "좋아요")
                        {
                            up = true;
                        }
                        if (!composer && n == "싫어요" && up)
                        {
                            feedback = true;
                            votes++;
                            up = false;
                        }
                    }
                }
                var now = DateTime.UtcNow;

                bool fresh = prev != null && (prev.state == "완료" || votes > prev.votes);
                string state = BazeState(stop, feedback && fresh, composer, prev);
                Chat row = new Chat { id = id, title = Short(title), state = state, last = now };
                row.votes = votes;
                if (state == "작업 중")
                {
                    row.start = prev != null && prev.state == state ? prev.start : now;
                    if (prev != null && prev.state == state)
                        row.votes = prev.votes;
                }
                if (state == "완료" && prev != null)
                {
                    row.start = prev.start;
                    if (prev.state == state)
                        row.last = prev.last;
                }
                result[id] = row;
            }
            catch
            {
            }
        history = result;
        return result.Values.ToList();
    }
    static async void Browser()
    {
        if (!baze || checking)
            return;
        checking = true;
        try
        {
            var r = await Task.Run(() => ReadWeb());
            if (baze)
                web = r;
        }
        catch
        {
            web.Clear();
        }
        checking = false;
        Redraw();
    }
}
