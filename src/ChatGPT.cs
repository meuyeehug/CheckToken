using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
partial class Meter
{
    static bool chatEnabled = true, chatChecking;
    static Tracker chatTracker = new Tracker { Completed = c => NotifyChat("ChatGPT", c) };
    static List<Chat> general = new List<Chat>();
    static Deck chatDeck = new Deck();
    static string chatHint = "열린 대화 확인 중";
    static int generation;
    static bool ChatUrl(string raw, out string id)
    {
        id = "";
        Uri u;
        if (!Uri.TryCreate(raw, UriKind.Absolute, out u) || u.Scheme != "https" ||
            (u.Host != "chatgpt.com" && u.Host != "chat.openai.com"))
            return false;
        var m = Regex.Match(u.AbsolutePath, @"^/(?:g/[^/]+/)?c/([a-zA-Z0-9_-]+)/?$");
        if (!m.Success)
            return false;
        id = "chat/" + m.Groups[1].Value;
        return true;
    }
    static string CleanTitle(string title)
    {
        var t = Regex.Replace(title ?? "", @"(?i)^ChatGPT\s*[-–—|·:]\s*|\s*[-–—|·]\s*ChatGPT$", "").Trim();
        if (Regex.IsMatch(t, @"(?i)^(ChatGPT|Codex|OpenAI|New chat|새 채팅|새 대화)$"))
            return "";
        return Short(t);
    }
    class Signals
    {
        public bool stop, composer, send, problem, interrupted, plainStop;
        public int feedback;
        public bool promptSeen, answered;
        public string question = "";
        public int ratings;
        public string selected = "";
        public void Note(string n, string id, ControlType kind, bool active)
        {
            if (kind == ControlType.Edit &&
                Regex.IsMatch(n,
                              @"(?i)ChatGPT|무엇을 도와|무엇이든 물어|메시지 보내|Ask anything|Message ChatGPT"))
                composer = true;
            if (id == "prompt-textarea")
                composer = true;
            if (kind == ControlType.Button)
            {
                if (Regex.IsMatch(n, @"(?i)^(중지|정지|Stop)$"))
                    plainStop = true;
                if (Regex.IsMatch(n, @"(?i)^(프롬프트 공유|Share prompt|메시지 편집|Edit message)$"))
                {
                    promptSeen = true;
                    answered = false;
                    problem = interrupted = false;
                    question = "";
                }
                if (Regex.IsMatch(n, @"(?i)^(피드백|Feedback|Give feedback|응답 피드백)$"))
                {
                    feedback++;
                    answered = true;
                }
                if (id == "stop-button" ||
                    Regex.IsMatch(n, @"(?i)^(stop " +
                                     @"(generating|streaming|responding|response|answering)|(?:응답|답변|메시지|" +
                                     @"스트리밍|생성|출력)(?: 생성)?\s*(?:중지|중단|정지|멈추기)(?:하기)?)$"))
                    stop = true;
                if (id == "send-button" ||
                    Regex.IsMatch(
                        n, @"(?i)^(?:Send prompt|Send message|프롬프트 전송|메시지 보내기|프롬프트 보내기)$"))
                    send = true;
                if (id == "good-response-turn-action-button" ||
                    Regex.IsMatch(n, @"(?i)^(?:Good response|좋은 응답|좋은 답변|유용한 답변|응답이 좋습니다)$"))
                {
                    ratings++;
                    answered = true;
                }
                if (Regex.IsMatch(n, @"(?i)^(답변 제출|선택 제출|답변 보내기|submit answers?|submit choices?)$"))
                    question = "답변 필요";
                if (Regex.IsMatch(n, @"(?i)^(승인|승인하기|한 번 허용|실행 허용|allow once|approve|approve once)$"))
                    question = "승인 필요";
                if (Regex.IsMatch(n, @"(?i)^(Retry response|응답 다시 시도|오류로 다시 시도|생성 다시 시도|Retry generation)$"))
                    problem = true;
                if (Regex.IsMatch(n, @"(?i)^(Continue generating|계속 생성하기|생성 계속하기)$"))
                    interrupted = true;
            }
            if (active && n.Length > 0 && n.Length < 160)
                selected = CleanTitle(n);
        }
    }
    static Chat Evaluate(string id, string title, Signals sig, Chat prev, DateTime now)
    {
        var row = new Chat { id = id, title = title, state = "열림", last = now, votes = sig.ratings };
        if (sig.question != "" || sig.stop)
        {
            row.state = sig.question != "" ? sig.question : "작업 중";
            row.start = now;
            if (prev != null && (Running(prev) || prev.state == "상태 미확인"))
            {
                row.votes = prev.votes;
                row.start = prev.start;
            }
        }
        else if (sig.problem || sig.interrupted)
        {
            row.state = sig.problem ? "오류" : "중단";
        }
        else if (sig.promptSeen && sig.answered)
        {
            row.state = "완료";
            if (prev != null)
            {
                row.start = prev.start;
                if (prev.state == "완료" && prev.votes == sig.ratings)
                    row.last = prev.last;
            }
        }
        else if (prev != null && (Running(prev) || prev.state == "상태 미확인" || prev.state == "열림"))
        {
            row.start = prev.start;
            if (!sig.promptSeen && sig.ratings > prev.votes)
                row.state = "완료";
            else if (!Running(prev))
            {
                row.state = prev.state;
                row.votes = Math.Max(prev.votes, row.votes);
            }
            else if (now - prev.last < TimeSpan.FromSeconds(5))
            {
                row.state = "작업 중";
                row.last = prev.last;
                row.votes = prev.votes;
            }
            else
            {
                row.state = "상태 미확인";
                row.votes = prev.votes;
            }
        }
        else if (prev != null && prev.state == "완료" && !sig.promptSeen && sig.ratings > prev.votes)
        {
            row.state = "완료";
        }
        else if (prev != null && !sig.promptSeen && prev.votes == sig.ratings &&
                 (prev.state == "완료" || prev.state == "중단" || prev.state == "오류"))
        {
            row.state = prev.state;
            row.start = prev.start;
            row.last = prev.last;
        }
        return row;
    }
    static List<Chat> ReadGeneral(List<Chat> before)
    {
        var results = new Dictionary<string, Chat>();
        var windows = AutomationElement.RootElement.FindAll(
            TreeScope.Children,
            new OrCondition(new PropertyCondition(AutomationElement.ClassNameProperty, "Chrome_WidgetWin_1"),
                            new PropertyCondition(AutomationElement.ClassNameProperty, "MozillaWindowClass")));
        foreach (AutomationElement win in windows)
            try
            {
                string app;
                using (var p = Process.GetProcessById(win.Current.ProcessId)) app =
                    p.ProcessName.ToLowerInvariant();
                bool desktop = app == "chatgpt";
                if (!desktop && !Regex.IsMatch(app, "^(chrome|msedge|whale|brave|firefox|vivaldi|opera|arc)$"))
                    continue;
                var doc = win.FindFirst(
                    TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
                if (doc == null)
                    continue;
                string raw = doc.GetCurrentPropertyValue(ValuePattern.ValueProperty, true) as string;
                string id;
                bool onWeb = ChatUrl(raw, out id);
                if (!desktop && !onWeb)
                    continue;
                string title = CleanTitle(doc.Current.Name);
                if (!onWeb && !String.IsNullOrEmpty(raw) && Regex.IsMatch(raw, @"(?i)^https?://"))
                    continue;
                var sig = new Signals();
                var cache = new CacheRequest();
                cache.Add(AutomationElement.NameProperty);
                cache.Add(AutomationElement.AutomationIdProperty);
                cache.Add(AutomationElement.ControlTypeProperty);
                cache.Add(AutomationElement.IsOffscreenProperty);
                cache.Add(SelectionItemPattern.IsSelectedProperty);
                cache.AutomationElementMode = AutomationElementMode.None;
                using (cache.Activate())
                {
                    var items = doc.FindAll(
                        TreeScope.Descendants,
                        new OrCondition(
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Hyperlink),
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem),
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document),
                            new PropertyCondition(AutomationElement.AutomationIdProperty, "prompt-textarea")));
                    foreach (AutomationElement el in items)
                    {
                        var k = el.Cached.ControlType;
                        if (k == ControlType.Document)
                            break;
                        bool sel =
                            (k == ControlType.ListItem || k == ControlType.Hyperlink || k == ControlType.Button) &&
                            Object.Equals(el.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty, true),
                                          true);
                        if (k != ControlType.Button && k != ControlType.Edit && !sel &&
                            el.Cached.AutomationId != "prompt-textarea")
                            continue;
                        sig.Note((el.Cached.Name ?? "").Trim(), el.Cached.AutomationId, k, sel);
                    }
                }
                if (!onWeb)
                {
                    if (sig.question == "" && !sig.problem && !sig.interrupted && !sig.composer && !sig.send && !sig.stop && !sig.plainStop && sig.ratings == 0 && sig.feedback == 0)
                        continue;
                    if (title == "")
                        title = sig.selected;
                    if (title == "")
                        title = "제목 미제공";
                    id = "app/" + win.Current.NativeWindowHandle + "/" + title;
                }
                sig.stop |= sig.plainStop;
                sig.ratings = Math.Max(sig.ratings, sig.feedback);
                if (title == "")
                    title = "제목 미제공";
                Chat old = before.FirstOrDefault(c => c.id == id);
                var row = Evaluate(id, title, sig, old, DateTime.UtcNow);
                row.browserWindow = win.Current.NativeWindowHandle;
                // initialRoute belongs to window creation and can point to a different chat.
                if (desktop && !onWeb && !String.IsNullOrEmpty(raw) &&
                    raw.IndexOf("initialRoute=", StringComparison.OrdinalIgnoreCase) < 0)
                    row.routeId = Regex.Match(Uri.UnescapeDataString(raw),
                        @"(?i)[a-f0-9]{8}-(?:[a-f0-9]{4}-){3}[a-f0-9]{12}").Value;
                if (!results.ContainsKey(id) || row.state == "작업 중")
                    results[id] = row;
            }
            catch
            {
            }
        return results.Values.OrderByDescending(Running).ToList();
    }
    static async void CheckGeneral()
    {
        if (!chatEnabled || chatChecking)
            return;
        chatChecking = true;
        int token = generation;
        var prev = chatTracker.Snapshot().Values.ToList();
        var scan = DateTime.UtcNow;
        try
        {
            var next = await Task.Run(() => ReadGeneral(prev));
            if (chatEnabled && generation == token)
            {
                general = chatTracker.Merge(next, scan);
                chatHint = "열린 대화 감지 대기";
            }
        }
        catch
        {
            if (!chatEnabled || generation != token) return;
            general = chatTracker.Merge(new List<Chat>(), scan);
            chatHint = "창 확인 필요";
        }
        finally
        {
            chatChecking = false;
        }
        Redraw();
    }
    static void GeneralCard()
    {
        if (!chatEnabled)
        {
            chatDeck.Hide();
            return;
        }
        var panel = new StackPanel();
        AddCard(panel);
        var head = new Grid();
        head.Children.Add(Text("ChatGPT", 14, 2, true));
        var note = Text(general.Count == 0  ? chatHint
                        : general.Count > 1 ? general.Count + "개 대화"
                                            : "일반 채팅",
                        11, 3, false);
        note.HorizontalAlignment = HorizontalAlignment.Right;
        head.Children.Add(note);
        panel.Children.Add(head);
        panel.ToolTip = "선택된 ChatGPT 대화를 확인합니다. 배경 탭과 일부 앱 화면은 감지되지 않을 수 있어요.";
        ConversationRows(panel, chatDeck, general.ToArray());
    }
    static void StartGeneral()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += delegate
        {
            CheckGeneral();
        };
        timer.Start();
        CheckGeneral();
    }
}
