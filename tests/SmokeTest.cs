using System;
using System.Windows.Automation;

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
        chat.Accept(@"{""timestamp"":""2026-01-01T00:02:00Z"",""type"":""event_msg"",""payload"":{""type"":""" +
                    @"task_complete"",""turn_id"":""a""}}");
        Check(chat.state == "완료", "Codex completion");
    }
}
