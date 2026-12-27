using System;
using System.Windows.Automation;
using System.Windows.Controls;
using D = System.Collections.Generic.Dictionary<string, object>;

class SmokeTest
{
    [STAThread]
    static void Main()
    {
        Meter.TestOffline();
    }
}

partial class Meter
{
    static void Check(bool ok, string name)
    {
        if (!ok)
            throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    public static void TestOffline()
    {
        var viewing = new Chat { id = "/c/demo", title = "인사 나누기" };
        Check(ViewingChat("BAZE", viewing, "chrome", "인사 나누기 | BAZE - Chrome", 11), "Visible BAZE conversation");
        Check(!ViewingChat("BAZE", viewing, "chrome", "업무 문서 - Chrome", 11) &&
              !ViewingChat("BAZE", viewing, "excel", "인사 나누기", 12), "Other tab or app gets popup");
        viewing.hiddenTab = true;
        Check(!ViewingChat("ChatGPT", viewing, "chrome", "ChatGPT - Chrome", 11), "Hidden conversation gets popup");
        viewing.hiddenTab = false;
        viewing.tabFocused = false;
        Check(!ViewingChat("BAZE", viewing, "chrome", "인사 나누기 | BAZE", 11), "Other browser window active");
        viewing.tabFocused = true;
        Check(ViewingChat("ChatGPT", viewing, "chrome", "Dynamic title", 11), "Focused browser conversation");
        viewing.tabFocused = null;
        viewing.browserWindow = 11;
        Check(ViewingChat("ChatGPT", viewing, "chatgpt", "ChatGPT", 11) &&
              !ViewingChat("ChatGPT", viewing, "chrome", "ChatGPT", 12), "Desktop window identity");
        viewing.browserWindow = 0;
        Check(ViewingChat("Codex", viewing, "codex", "Codex", 1) &&
              ViewingChat("Claude Code", viewing, "windowsterminal", "Claude Code", 2) &&
              ViewingChat("Gemini · Antigravity", viewing, "antigravity", "Antigravity", 3) &&
              !ViewingChat("Codex", viewing, "chrome", "Codex guide", 2), "Foreground desktop providers");
        var workingChat = new Chat { state="작업 중" };
        var doneChat = new Chat { state="완료" };
        Check(FinishedTurn(workingChat, doneChat) && !FinishedTurn(null, doneChat) &&
              !FinishedTurn(doneChat, doneChat) && !FinishedTurn(workingChat, new Chat { state="오류" }),
              "Local completions exclude history, duplicates and errors");
        var stopData = new D { {"conversationId", Guid.NewGuid().ToString()}, {"hookEventName","Stop"},
            {"terminationReason","NO_TOOL_CALL"}, {"fullyIdle",true}, {"lastUserInput","synthetic-private-message"} };
        var frame = AgentStopFrame(stopData);
        Check(frame != null && !System.Text.Encoding.UTF8.GetString(frame).Contains("synthetic-private-message"),
              "Antigravity completion excludes input");
        stopData["terminationReason"] = "USER_CANCELED";
        Check(AgentStopFrame(stopData) == null, "No alert on cancelled agent");
        // Synthetic values only: validate the direct credit contract without network calls.
        var pool = new D { {"quota", 100m}, {"used", 25m}, {"remaining", 75m} };
        var validCredit = new D { {"object", "credit_balance"}, {"monthly_allocated", pool},
            {"org_granted", pool}, {"purchased", pool}, {"total", pool} };
        Check(ValidateBazeCredits(validCredit) == validCredit, "Direct BAZE credit response");
        var bearer = CreateBazeRequest("synthetic", true);
        var legacy = CreateBazeRequest("synthetic", false);
        Check(bearer.RequestUri.AbsoluteUri == "https://api.baze.co/v1/gateway/credits/" &&
            legacy.RequestUri == bearer.RequestUri, "BAZE official credits endpoint");
        Check(bearer.Headers["Authorization"] == "Bearer synthetic" && bearer.Headers["x-api-key"] == null &&
            legacy.Headers["Authorization"] == null && legacy.Headers["x-api-key"] == "synthetic" &&
            !bearer.AllowAutoRedirect && !legacy.AllowAutoRedirect, "BAZE isolated authentication headers");
        bool retry;
        foreach (string reason in new[] { "disabled", "admin_disabled", "auto_disabled", "expired", "revoked", "held", "rejected", "unknown" })
        {
            string body = "{\"detail\":{\"data\":{\"reason\":\"" + reason + "\"}},\"message\":\"synthetic-secret\"}";
            string feedback = BazeAuthError(new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes(body)), out retry);
            Check(!retry, "No alternate header for status " + reason);
            Check((feedback == BazeHttpError(401)) == (reason == "unknown") && !feedback.Contains("synthetic-secret"),
                "BAZE authentication feedback " + reason);
        }
        string invalidBody = "{\"detail\":{\"code\":401,\"message\":\"authentication_error - Invalid API key\"}}";
        Check(BazeAuthError(new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes(invalidBody)), out retry).Contains("인식") && retry,
            "BAZE invalid key response");
        bool masked = false;
        try { BazeKey("synthetic****masked"); }
        catch (BazeCreditException) { masked = true; }
        Check(masked, "BAZE masked input");
        bool rejected = false;
        try { ValidateBazeCredits(new D {{"object", "credit_balance"}}); }
        catch (System.IO.InvalidDataException) { rejected = true; }
        Check(rejected, "Reject incomplete direct credit response");
        rejected = false;
        try { BazeKey("{\"key\":\"synthetic\"}"); }
        catch (BazeCreditException) { rejected = true; }
        Check(rejected && BazeKey("  synthetic-key  ") == "synthetic-key", "API key input validation");
        Check(BazeHttpError(401).Contains("만료") && BazeHttpError(403).Contains("권한") &&
            BazeHttpError(429).Contains("제한"), "Specific BAZE HTTP error feedback");
        string originalDir = dir;
        string keyTestDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "CheckToken-key-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            dir = keyTestDir;
            SaveBazeKey("synthetic-test-key");
            Check(ReadBazeKey() == "synthetic-test-key" &&
                System.Text.Encoding.UTF8.GetString(System.IO.File.ReadAllBytes(BazeKeyPath())).IndexOf("synthetic-test-key", StringComparison.Ordinal) < 0,
                "DPAPI key roundtrip and no plaintext file");
            SaveBazeKey("synthetic-replacement-key");
            Check(ReadBazeKey() == "synthetic-replacement-key", "Replace encrypted key");
        }
        finally
        {
            dir = originalDir;
            if (System.IO.Directory.Exists(keyTestDir)) System.IO.Directory.Delete(keyTestDir, true);
        }
        ApplyEvent(new D { {"service","gpt"}, {"state","connected"}, {"hidden",true} });
        Check(bazeHidden == default(DateTime), "Separate GPT and BAZE connections");
        Check(BazeMenu("API 키") && BazeMenu("마이페이지") && BazePlaceholder("새 채팅") &&
              !BazeMenu("API 키 사용법") && !BazePlaceholder("인사 나누기"), "BAZE navigation filter");
        ApplyEvent(new D { {"service","baze"}, {"state","connected"}, {"hidden",true} });
        Check(BazeStatus().Contains("배경") && !BazeStatus().Contains("완료"),
              "Hidden BAZE heartbeat without false completion");
        var now = DateTime.UtcNow;
        var idle = new Chat {state="열림",votes=1};
        var noise = BazeObservation(idle,false,true,true,2,now,new Signals());
        Check(noise.state != "완료", "BAZE old feedback alone cannot complete");
        var working = BazeObservation(idle,true,false,true,1,now,new Signals());
        var flicker = BazeObservation(working,false,true,true,2,now.AddSeconds(3),new Signals());
        Check(flicker.state == "작업 중", "BAZE transient stop disappearance");
        var resume = BazeObservation(flicker,true,true,true,2,now.AddSeconds(3.4),new Signals());
        var settle = BazeObservation(resume,false,true,true,2,now.AddSeconds(5),new Signals());
        Check(settle.state != "완료" && BazeObservation(settle,false,true,true,2,now.AddSeconds(7),new Signals()).state=="완료",
              "BAZE sustained completion after rerender");
        var plan = new RefreshPlan();
        plan.Begin(now);
        plan.Finish(now.AddSeconds(1),true,15);
        Check(plan.due == now.AddSeconds(16), "Normal credit refresh interval");
        plan.Changed(now.AddSeconds(2));
        Check(plan.due == now.AddSeconds(5), "Coalesce rapid refresh events");
        plan.Begin(now.AddSeconds(5));
        plan.Changed(now.AddSeconds(6));
        plan.Finish(now.AddSeconds(8),true,30);
        Check(plan.due == now.AddSeconds(10), "Preserve event during request");
        plan.Finish(now,false,30);
        plan.Changed(now.AddSeconds(2));
        Check(plan.due == now.AddSeconds(15), "Backoff survives new events");
        plan.Finish(now,false,30);
        Check(plan.due == now.AddSeconds(30), "Exponential retry");
        var rate = new D { {"limit_id","codex"}, {"primary",new D { {"used_percent",13.0},
            {"window_minutes",300}, {"resets_at",1900000000} }},
            {"secondary",new D { {"used_percent",90.0} }} };
        var local = FromLimits(rate);
        Check(Left((D)local["primary"]) == 87 && Left((D)local["secondary"]) == 10, "Live session and weekly quotas");
        var quotaPayload = new D { {"rate_limits",rate} };
        QueueQuota(quotaPayload,now);
        ConsumeQuota();
        ((D)rate["primary"])["used_percent"] = 99;
        QueueQuota(quotaPayload,now.AddSeconds(-1));
        ConsumeQuota();
        Check(Left((D)data[0]["primary"])==87, "Stale local quota ignored");
        rate["limit_id"] = "unrelated";
        Check(FromLimits(rate)==null, "Ignore unrelated quota pools");
        data[0]=null;
        var cc = new Chat();
        ClaudeEvent(cc,new D { {"type","ai-title"},{"aiTitle","프로젝트"} });
        ClaudeEvent(cc,new D { {"type","user"} });
        Check(cc.title=="프로젝트" && Running(cc), "Claude title and work start");
        ClaudeEvent(cc,new D { {"type","assistant"},{"message",new D { {"stop_reason","tool_use"} }} });
        Check(Running(cc), "Claude tool call is not completion");
        ClaudeEvent(cc,new D { {"type","assistant"},{"message",new D { {"stop_reason","end_turn"} }} });
        Check(cc.state=="완료", "Claude completion");
        int originalTheme = theme;
        for (theme = 0; theme < colors.Length; theme++)
        for (int provider = 0; provider < 3; provider++)
        foreach (int n in new[] { 11, 10, 1, 0, -1, 100 })
        {
            var panel = new StackPanel();
            Gauge(panel, n < 0 ? null : new D { { "usedPercent", 100 - n } }, 1, provider);
            var group = (StackPanel)panel.Children[0];
            var ring = (Grid)group.Children[0];
            var arc = (System.Windows.Shapes.Ellipse)ring.Children[ring.Children.Count - 1];
            var label = (TextBlock)(provider == 0 ? ((Viewbox)group.Children[2]).Child : group.Children[2]);
            bool low = n >= 0 && n <= 10;
            if ((label.Foreground == WarningInk()) != low || (arc.Stroke == WarningInk()) != low)
                throw new Exception("Quota color at " + n);
        }
        theme = originalTheme;
        Check(true, "Quota warning across themes and providers");
        var credits = new D { { "quota", 200 }, { "remaining", 20m } };
        Check(LowCredits(credits), "Credit warning at 10%");
        credits["remaining"] = 20.01m;
        Check(!LowCredits(credits), "Normal credit color above 10%");
        credits["quota"] = credits["remaining"] = 0;
        Check(!LowCredits(credits), "No warning for unallocated credits");
        Func<int, int> remaining = n =>
            Left(new System.Collections.Generic.Dictionary<string, object> { { "usedPercent", n } });
        Check(remaining(0) == 100 && remaining(25) == 75 && remaining(100) == 0, "Remaining quota");
        Check(Countdown(TimeSpan.FromMinutes(59)) == "59분 남음" &&
                  Countdown(TimeSpan.FromHours(25)) == "1일 1시간",
              "Countdown");
        var g = Google("Gemini Models\tWeekly Limit Remaining\t75%\t\nOther Models\tWeekly Limit Remaining\t2%");
        Check(Left((System.Collections.Generic.Dictionary<string, object>)g["secondary"]) == 75,
              "Gemini model filter");
        Check(BazeState(false, true, true, null) == "열림", "BAZE existing conversation");
        var time = DateTime.UtcNow;
        var signals = new Signals { stop = true };
        var first = Evaluate("demo", "테스트", signals, null, time);
        signals.stop = false;
        signals.Note("프롬프트 공유", "", ControlType.Button, false);
        signals.Note("피드백", "", ControlType.Button, false);
        var done = Evaluate("demo", "테스트", signals, first, time.AddSeconds(3));
        Check(first.state == "작업 중" && done.state == "완료", "ChatGPT completion");
        var tracker = new Tracker();
        tracker.Merge(new System.Collections.Generic.List<Chat> { first }, time);
        tracker.Merge(new System.Collections.Generic.List<Chat>(), time);
        Check(tracker.VisibleAt(time.AddSeconds(6))[0].state == "확인 중" &&
              tracker.VisibleAt(time.AddMinutes(2)).Count == 0, "Hidden window without false completion");
        var restored = tracker.Snapshot()["demo"];
        Check(Evaluate("demo", "테스트", new Signals { ratings = 1 }, restored, time.AddMinutes(3)).state == "완료",
              "ChatGPT after hidden window");
        var waiting = new Chat { state = BazeState(false, false, true, restored) };
        Check(waiting.state == "응답 대기" && BazeState(false, true, true, waiting) == "완료",
              "Delayed BAZE feedback");
        Check(tracker.VisibleAt(time.AddHours(2)).Count == 0 && tracker.Snapshot().Count == 0, "Expire history");
        tracker.Push(done, time);
        Check(tracker.Merge(new System.Collections.Generic.List<Chat> { first }, time.AddSeconds(-1))[0].state == "완료",
              "Old window scan cannot overwrite a tab completion");
        var pair = new Deck();
        var other = new Chat { id = "other", state = "작업 중", start = time.AddSeconds(1) };
        pair.Sync(new[] { first, other });
        var finished = new[] { done, new Chat { id = "other", state = "완료" } };
        pair.Sync(finished);
        Check(pair.playing == first.id && !pair.Next(false), "Prioritize first completion");
        pair.began = time.AddSeconds(-5);
        Check(pair.Next(false), "Advance queued completion");
        pair.Sync(finished);
        Check(pair.playing == "other" && pair.pending.Count == 0, "Show second completion once");
        stack = new StackPanel();
        Slot(stack, pair, finished);
        Check(stack.Children.Count == 1, "Render completion card");
        pair.began = time.AddMinutes(-5);
        pair.playing = "";
        pair.Next(true);
        Slot(new StackPanel(), pair, finished);
        var bright = (Border)pair.viewport.Children[0];
        Check(bright.BorderThickness.Left == 3 &&
              bright.Background.HasAnimatedProperties == System.Windows.SystemParameters.ClientAreaAnimation,
              "Persistent highlight when returning to a completed slide");
        Slot(new StackPanel(), pair, new[] { first });
        Check(((Border)pair.viewport.Children[0]).BorderThickness.Left == 0,
              "Remove highlight when work resumes");
        chats.Add(new Chat { id = "codex-demo", title = "토큰 사용량 확인 앱 만들기", state = "완료", last = time });
        general.Add(new Chat { id = "chat/demo", title = "수학 문제 풀이", state = "작업 중", start = time });
        Check(IsGuardian(@"{""type"":""session_meta"",""payload"":{""source"":{""subagent"":{""other"":""guardian""}}}}") &&
              !IsGuardian(@"{""type"":""session_meta"",""payload"":{""source"":""vscode"",""title"":""Guardian review""}}"),
              "Exclude only internal Guardian reviews");
        var mirror = new Chat { id = "app/1/demo", title = chats[0].title, state = "완료" };
        Func<int> total = () => System.Linq.Enumerable.Count(MergeConversations(chats.ToArray(), new[] { mirror }));
        Check(total() == 1, "Unique desktop mirror");
        mirror.state = "작업 중";
        Check(total() == 1, "Desktop status lag does not duplicate the Codex row");
        mirror.routeId = "another-id";
        Check(total() == 2, "Keep distinct IDs with the same title");
        mirror.routeId = chats[0].id;
        mirror.state = "작업 중";
        Check(total() == 1, "Same route across different states");
        mirror.id = "chat/different";
        mirror.state = "완료";
        Check(total() == 2, "Independent web chat with matching title");
        var mixed = new StackPanel();
        CombinedSlot(mixed);
        Check(mixed.Children.Count == 1 && chatDeck.ids.Count == 2 && chatDeck.sourceLabels,
              "Single slide for Codex and ChatGPT");
        chatDeck.Next(true);
        CombinedSlot(new StackPanel());
        Check(chatDeck.current == "codex-demo", "Switch between services");
        listMode = true;
        mixed = new StackPanel();
        CombinedSlot(mixed);
        Check(mixed.Children.Count == 2 && mixed.Children[0] == chatDeck.rows["chat/demo"].viewport &&
              chatDeck.rows["codex-demo"].selected.state == "완료", "Vertical list and active first");
        var menu = new ContextMenu();
        Controls(menu);
        Check(((MenuItem)((MenuItem)menu.Items[0]).Items[1]).IsChecked, "List menu selection");
        var temp = System.IO.Path.GetTempFileName();
        var original = prefs;
        int notifications = 0;
        var alerts = new Tracker { Completed = delegate { notifications++; } };
        alerts.Push(new Chat { id="a", state="작업 중", turn="one" }, now);
        alerts.Push(new Chat { id="a", state="완료", turn="one" }, now);
        alerts.Push(new Chat { id="a", state="완료", turn="one" }, now);
        alerts.Merge(new System.Collections.Generic.List<Chat> {
            new Chat { id="a", state="완료" }, new Chat { id="b", state="열림" }
        }, now.AddSeconds(6));
        Check(notifications == 1, "Single notification across duplicate completion signals");
        alerts.Push(new Chat { id="a", state="작업 중", turn="two" }, now.AddSeconds(8));
        alerts.Push(new Chat { id="a", state="완료", turn="two" }, now.AddSeconds(10));
        Check(notifications == 2, "Notify again for a new turn");
        alerts.Push(new Chat { id="a", state="완료", turn="other-tab", last=now.AddSeconds(11) }, now.AddSeconds(11));
        alerts.Push(new Chat { id="a", state="완료", turn="one" }, now.AddSeconds(12));
        Check(notifications == 2, "Ignore second tab and delayed relay replay");
        alerts.Push(new Chat { id="a", state="작업 중", turn="three" }, now.AddSeconds(13));
        alerts.Push(new Chat { id="a", state="완료", turn="three" }, now.AddSeconds(16));
        alerts.Push(new Chat { id="b", state="완료", turn="four" }, now.AddSeconds(16));
        Check(notifications == 4, "Independent chats and subsequent answers still notify");
        try
        {
            prefs = temp;
            SaveOptions();
            listMode = false;
            Options();
            Check(listMode, "Remember layout");
        }
        finally { prefs = original; System.IO.File.Delete(temp); }
        listMode = false;
        CombinedSlot(new StackPanel());
        Check(chatDeck.rows.Count == 0 && chatDeck.ids.Count == 2, "Restore slide mode");
        chatEnabled = false;
        CombinedSlot(new StackPanel());
        Check(!chatDeck.sourceLabels && chatDeck.ids.Count == 1, "Codex only");
        chatEnabled = true;
        chats.Clear();
        general.Clear();
        chatDeck.Hide();
        signals.interrupted = true;
        Check(Evaluate("demo", "테스트", signals, first, time).state == "중단", "Interruption");
        var deck = new Deck();
        deck.Sync(new[] { first });
        deck.Sync(new[] { done });
        var start = deck.began;
        deck.Sync(new[] { done });
        Check(deck.playing == "demo" && deck.began == start, "Single completion animation");
        var chat = new Chat();
        chat.Accept(@"{""timestamp"":""2026-01-01T00:00:00Z"",""type"":""event_msg"",""payload"":{""type"":""" +
                    @"task_started"",""turn_id"":""a""}}");
        chat.Accept(@"{""timestamp"":""2026-01-01T00:01:00Z"",""type"":""event_msg"",""payload"":{""type"":""" +
                    @"task_complete"",""turn_id"":""b""}}");
        Check(Running(chat), "Ignore another turn's completion");
        var alert = chat.Copy();
        Action<string, string> emit = (kind, payload) => alert.Accept(
            "{\"timestamp\":\"2026-01-01T00:01:00Z\",\"type\":\"" + kind + "\",\"payload\":" + payload + "}");
        emit("response_item", @"{""type"":""function_call"",""name"":""request_user_input_async"",""call_id"":""q""}");
        emit("response_item", @"{""type"":""function_call_output"",""call_id"":""q"",""output"":""{\""accepted\"":true}""}");
        emit("event_msg", @"{""type"":""item_completed"",""item"":{""type"":""CommandExecution""}}");
        Check(alert.state == "답변 필요", "Async question stays orange during other work");
        emit("event_msg", @"{""type"":""item_completed"",""item"":{""type"":""UserMessage""}}");
        Check(alert.state == "작업 중", "Answer clears question");
        emit("event_msg", @"{""type"":""exec_approval_request""}");
        Check(alert.state == "승인 필요", "Approval request");
        emit("event_msg", @"{""type"":""turn_aborted"",""turn_id"":""a""}");
        Check(alert.state == "중단", "Codex interrupted");
        emit("event_msg", @"{""type"":""task_started"",""turn_id"":""c""}");
        emit("event_msg", @"{""type"":""task_complete"",""last_agent_message"":""어떤 색으로 할까요?""}");
        Check(alert.state == "답변 필요", "Question at end of response");
        tracker.Clear();
        tracker.Push(alert, time.AddSeconds(-6));
        var generic = new Chat { id = alert.id, state = "완료" };
        Check(tracker.Merge(new System.Collections.Generic.List<Chat> { generic }, time)[0].state == "답변 필요",
              "Question survives generic completion signal");
        var q = new Signals();
        q.Note("답변 제출", "", ControlType.Button, false);
        Check(Evaluate("q", "Q", q, first, time).state == "답변 필요" && !Attention(waiting.state) &&
              !Attention("확인 중"), "Question button vs. temporary detection gap");
        for (theme = 0; theme < colors.Length; theme++)
        {
            var d = new Deck();
            var test = new Chat { id = "warn", state = "작업 중", start = time };
            d.Sync(new[] { first, test });
            foreach (string state in new[] { "답변 필요", "승인 필요", "중단", "오류" })
            {
                test = new Chat { id = "warn", state = state, last = time };
                Slot(new StackPanel(), d, new[] { first, test });
                var card = (Border)d.viewport.Children[0];
                var ink = ((System.Windows.Media.SolidColorBrush)card.BorderBrush).Color;
                if (d.current != "warn" || ink.R <= ink.G || ink.G <= ink.B && Asking(state) ||
                    (Failed(state) && card.BorderBrush != WarningInk()))
                    throw new Exception("Alert color or priority: " + state);
            }
        }
        theme = originalTheme;
        Check(true, "Orange question and red interruption across themes");
        chat.Accept(@"{""timestamp"":""2026-01-01T00:02:00Z"",""type"":""event_msg"",""payload"":{""type"":""" +
                    @"task_complete"",""turn_id"":""a""}}");
        Check(chat.state == "완료", "Codex completion");
    }
}
