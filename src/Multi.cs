using System;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Media.Animation;
using D = System.Collections.Generic.Dictionary<string, object>;
partial class Meter
{
    static Window w;
    static T Get<T>(string name)
        where T : class
    {
        return (T)w.FindName(name);
    }
    static string Find()
    {
        foreach (var p in Process.GetProcessesByName("codex"))
            try
            {
                string path = p.MainModule.FileName;
                if (path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) +
                                        @"\WindowsApps\OpenAI.Codex_",
                                    StringComparison.OrdinalIgnoreCase) &&
                    path.EndsWith(@"\resources\codex.exe", StringComparison.OrdinalIgnoreCase))
                    return path;
            }
            catch
            {
            }
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                               @"npm\node_modules\@openai\codex");
        if (Directory.Exists(dir))
            foreach (string f in Directory.GetFiles(dir, "codex.exe", SearchOption.AllDirectories))
                if (f.Contains("pc-windows-msvc"))
                    return f;
        throw new FileNotFoundException();
    }
    static D Read(Process p, int id)
    {
        var js = new JavaScriptSerializer();
        for (;;)
        {
            string line = p.StandardOutput.ReadLine();
            if (line == null)
                throw new IOException();
            D obj = js.Deserialize<D>(line);
            if (!obj.ContainsKey("id") || Convert.ToString(obj["id"]) != id.ToString())
                continue;
            if (obj.ContainsKey("error"))
                throw new IOException();
            return (D)obj["result"];
        }
    }
    static D Query()
    {
        using (var p = new Process())
        {
            p.StartInfo = new ProcessStartInfo(Find(), "app-server") {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            };
            p.StartInfo.EnvironmentVariables.Remove("BAZE_API_KEY");
            p.Start();
            p.BeginErrorReadLine();
            using (var timer = new System.Threading.Timer(delegate {
                try
                {
                    p.Kill();
                }
                catch
                {
                }
            }, null, 45000, -1))
            try
            {
                p.StandardInput.WriteLine(@"{""method"":""initialize"",""id"":1,""params"":{""clientInfo"":{""" +
                                          @"name"":""checktoken"",""version"":""1.0""}}}");
                Read(p, 1);
                p.StandardInput.WriteLine(@"{""method"":""initialized"",""params"":{}}");
                p.StandardInput.WriteLine(@"{""method"":""account/rateLimits/read"",""id"":2,""params"":{}}");
                D result = Read(p, 2);
                D map = result.ContainsKey("rateLimitsByLimitId") ? result["rateLimitsByLimitId"] as D : null;
                if (map != null && map.ContainsKey("codex"))
                    return (D)map["codex"];
                return (D)result["rateLimits"];
            }
            finally
            {
                try
                {
                    p.StandardInput.Close();
                    if (!p.WaitForExit(1500))
                        p.Kill();
                }
                catch
                {
                }
            }
        }
    }
    static string dir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AgentFloat");
    static string file = Path.Combine(dir, "settings.txt"),
                  claude = Path.Combine(dir, @"node_modules\@anthropic-ai\claude-code\bin\claude.exe"),
                  agy = Path.Combine(dir, "agy.exe");
    static ProcessStartInfo Start(string exe, string args, bool ui)
    {
        var s = new ProcessStartInfo(exe, args) { WorkingDirectory = dir,
                                                  UseShellExecute = false,
                                                  CreateNoWindow = !ui,
                                                  RedirectStandardOutput = !ui,
                                                  RedirectStandardError = !ui,
                                                  RedirectStandardInput = !ui,
                                                  StandardOutputEncoding = ui ? null : System.Text.Encoding.UTF8 };
        foreach (var k in new[] { "ANTHROPIC_AUTH_TOKEN", "ANTHROPIC_BASE_URL", "ANTHROPIC_API_KEY",
                                  "CLAUDE_CODE_OAUTH_TOKEN", "GEMINI_API_KEY", "GOOGLE_API_KEY" })
            s.EnvironmentVariables.Remove(k);
        s.EnvironmentVariables.Remove("BAZE_API_KEY");
        return s;
    }
    static D Run(string exe, string args)
    {
        using (var p = Process.Start(Start(exe, args, false)))
        {
            p.StandardInput.Close();
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(35000))
            {
                p.Kill();
                throw new IOException();
            }
            if ((stderr.Result + stdout.Result).IndexOf("please sign in", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new UnauthorizedAccessException();
            return new JavaScriptSerializer().Deserialize<D>(stdout.Result) ?? new D();
        }
    }
    static D Google(string s)
    {
        var r = new D();
        foreach (string line in s.Split('\n'))
        {
            var f = line.Trim().Split('\t');
            if (f.Length < 3 || !f[0].Trim().StartsWith("Gemini", StringComparison.OrdinalIgnoreCase) ||
                !f[1].ToLowerInvariant().Contains("remaining"))
                continue;
            string label = f[1].ToLowerInvariant();
            string key = label.Contains("weekly")                                  ? "secondary"
                         : label.Contains("five hour") || label.Contains("5 hour") ? "primary"
                                                                                   : null;
            double n;
            if (key == null || !f[2].Trim().EndsWith("%") ||
                !double.TryParse(f[2].Trim().TrimEnd('%'), System.Globalization.NumberStyles.Float,
                                 System.Globalization.CultureInfo.InvariantCulture, out n) ||
                n < 0 || n > 100)
                continue;
            D d = new D { { "usedPercent", 100 - n } };
            DateTimeOffset dt;
            if (f.Length > 3 && DateTimeOffset.TryParse(f[3], out dt))
                d["hint"] = dt.LocalDateTime.ToString("M월 d일 HH:mm") + " 초기화";
            r[key] = d;
        }
        return r;
    }
    static D Fetch(int i)
    {
        if (i == 0)
            return Query();
        if (i == 1)
        {
            var auth = Run(claude, "auth status");
            if (!auth.ContainsKey("loggedIn") || !Convert.ToBoolean(auth["loggedIn"]))
                throw new UnauthorizedAccessException();
            return Run(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                                    @"nodejs\node.exe"),
                       "claude.cjs");
        }
        D json = Run(agy, "usage --json");
        return Google(json.ContainsKey("response") ? Convert.ToString(json["response"]) : "");
    }
    static string[] names = { "Codex", "Claude Code", "Gemini · Antigravity" };
    static bool[] enabled = { true, false, false }, busy = new bool[3];
    static D[] data = new D[3];
    static string[] msg = { "조회 중…", "조회 중…", "조회 중…" }, stamp = new string[3];
    static string[][] colors = {
        new[] { "미드나이트", "#19212C", "#F6FAFF", "#C5D0DC", "#61E7BD", "#93B9FF", "#414D5E" },
        new[] { "눈꽃", "#F7F9FC", "#18253A", "#445167", "#008568", "#3E61CA", "#D6DFEB" },
        new[] { "라벤더", "#302640", "#FFF7FF", "#E2D4EF", "#D8ADFF", "#FFB2CF", "#584963" },
        new[] { "숲", "#142F2A", "#F4FFF7", "#C3E4D4", "#83E8AF", "#FAD389", "#395B50" },
        new[] { "복숭아", "#FFF0E8", "#492E2C", "#73514B", "#C54D32", "#9254B2", "#ECD3C9" }
    };
    static int theme;
    static System.Windows.Media.Brush Ink(int i)
    {
        return (System.Windows.Media.Brush) new System.Windows.Media.BrushConverter().ConvertFromString(
            colors[theme][i]);
    }
    static TextBlock Text(string s, int font, int c, bool bold)
    {
        return new TextBlock { Text = s,
                               Foreground = Ink(c),
                               FontSize = font,
                               FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                               VerticalAlignment = VerticalAlignment.Center,
                               FontFamily = new System.Windows.Media.FontFamily("Segoe UI, Malgun Gothic") };
    }
    static StackPanel stack;
    static bool Valid(D d)
    {
        return d != null && d.ContainsKey("usedPercent") && d["usedPercent"] != null;
    }
    static int Left(D d)
    {
        return (int)Math.Max(0, Math.Min(100, Math.Round(100 - Convert.ToDouble(d["usedPercent"]))));
    }
    class ClockFace
    {
        public Grid cycle = new Grid { Width = 60, Height = 23 };
        public TextBlock period, remaining;
        public DateTime resetUtc, rechecked;
    }
    static ClockFace[] faces;
    static string Countdown(TimeSpan span)
    {
        if (span <= TimeSpan.Zero)
            return "갱신 대기";
        if (span.TotalMinutes < 1)
            return "1분 미만";
        if (span.TotalDays >= 1)
            return span.Days + "일 " + span.Hours + "시간";
        int minutes = (int)Math.Ceiling(span.TotalMinutes);
        if (minutes < 60)
            return minutes + "분 남음";
        return minutes / 60 + "시간 " + (minutes % 60).ToString("00") + "분";
    }
    static void FadeLabel(TextBlock label, bool second)
    {
        var frames = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(12),
                                                         RepeatBehavior = RepeatBehavior.Forever };
        double[] times = { 0, 3.6, 4.8, 6, 9.6, 10.8, 12 };
        double[] values = second ? new double[] { 0, 0, 0, 1, 1, 0, 0 } : new double[] { 1, 1, 0, 0, 0, 0, 1 };
        for (int k = 0; k < times.Length; k++)
            frames.KeyFrames.Add(new EasingDoubleKeyFrame(values[k],
                                                          KeyTime.FromTimeSpan(TimeSpan.FromSeconds(times[k])),
                                                          new SineEase { EasingMode = EasingMode.EaseInOut }));
        label.BeginAnimation(UIElement.OpacityProperty, frames);
    }
    static void ClockTick()
    {
        if (faces == null || !enabled[0])
            return;
        bool refresh = false;
        foreach (var face in faces)
        {
            if (!face.cycle.IsLoaded)
                continue;
            var delta = face.resetUtc - DateTime.UtcNow;
            var text = Countdown(delta);
            if (face.remaining.Text != text)
                face.remaining.Text = text;
            if (delta <= TimeSpan.Zero && face.resetUtc != face.rechecked && !busy[0])
            {
                face.rechecked = face.resetUtc;
                refresh = true;
            }
        }
        if (refresh)
            Refresh(0);
    }
    static Grid ClockLabel(DateTime reset, int j)
    {
        if (faces == null)
        {
            faces = new[] { new ClockFace(), new ClockFace() };
            for (int k = 0; k < 2; k++)
            {
                var f = faces[k];
                f.period = Text(k == 0 ? "5시간" : "주간", 12, 3, false);
                f.remaining = Text("", 11, 3, true);
                f.period.HorizontalAlignment = HorizontalAlignment.Center;
                f.cycle.Children.Add(f.period);
                f.cycle.Children.Add(
                    new Viewbox { Child = f.remaining, StretchDirection = StretchDirection.DownOnly });
                FadeLabel(f.period, false);
                FadeLabel(f.remaining, true);
            }
        }
        var face = faces[j];
        face.resetUtc = reset;
        var cycle = face.cycle;
        var period = face.period;
        var remaining = face.remaining;
        var parent = cycle.Parent as Panel;
        if (parent != null)
            parent.Children.Remove(cycle);
        period.Foreground = Ink(3);
        remaining.Foreground = Ink(3);
        remaining.Text = Countdown(reset - DateTime.UtcNow);
        cycle.ToolTip = period.Text + " 한도 초기화까지 남은 시간 · " +
                        reset.ToLocalTime().ToString("M월 d일 HH:mm") + " 초기화";
        return cycle;
    }
    const int LowPercent = 10;
    static System.Windows.Media.Brush WarningInk()
    {
        return theme == 1 || theme == 4 ? System.Windows.Media.Brushes.Firebrick
                                        : System.Windows.Media.Brushes.LightCoral;
    }
    static string Gauge(StackPanel panel, D d, int j, int provider)
    {
        string title = j == 0 ? "5시간" : "주간";
        if (d != null && d.ContainsKey("windowDurationMins"))
        {
            int m = Convert.ToInt32(d["windowDurationMins"]);
            if (m > 0 && m != 300 && m != 10080)
                title = m % 60 == 0 ? m / 60 + "시간" : m + "분";
        }
        bool timed = provider == 0 && title == (j == 0 ? "5시간" : "주간") && d != null &&
                     d.ContainsKey("resetsAt") && d["resetsAt"] != null;
        var group = new StackPanel { Orientation = Orientation.Horizontal, Width = provider == 0 ? 121 : 120 };
        var ring = new Grid { Width = 17, Height = 17, Margin = new Thickness(0, 1, provider == 0 ? 4 : 7, 0) };
        int n = Valid(d) ? Left(d) : 0;
        bool low = Valid(d) && n <= LowPercent;
        ring.Children.Add(new System.Windows.Shapes.Ellipse {
            Stroke = low ? WarningInk() : Ink(6), Opacity = low && n > 0 ? .28 : 1, StrokeThickness = 3 });
        if (n > 0)
            ring.Children.Add(new System.Windows.Shapes.Ellipse {
                Stroke = low ? WarningInk() : Ink(4 + j), StrokeThickness = 3,
                StrokeDashArray =
                    new System.Windows.Media.DoubleCollection { n == 100 ? 16 : Math.PI * 14 / 3 * n / 100, 20 },
                RenderTransformOrigin = new Point(.5, .5),
                RenderTransform = new System.Windows.Media.RotateTransform(-90)
            });
        group.Children.Add(ring);
        if (timed)
        {
            var reset =
                new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(Convert.ToInt64(d["resetsAt"]));
            group.Children.Add(ClockLabel(reset, j));
        }
        else
            group.Children.Add(Text(title, 12, 3, false));
        var percent = Text((provider == 0 ? "" : "  ") + (Valid(d) ? n + "%" : "—"),
                           provider == 0 && n == 100 ? 14 : 16, 2, true);
        if (low)
            percent.Foreground = WarningInk();
        if (provider == 0)
            group.Children.Add(new Viewbox { Width = 40, Height = 23, StretchDirection = StretchDirection.DownOnly,
                                             Child = percent });
        else
            group.Children.Add(percent);
        panel.Children.Add(group);
        string hint = "초기화 정보 없음";
        if (d != null && d.ContainsKey("hint") && !String.IsNullOrWhiteSpace(Convert.ToString(d["hint"])))
            hint = Convert.ToString(d["hint"]);
        if (d != null && d.ContainsKey("resetsAt") && d["resetsAt"] != null)
            hint = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                       .AddSeconds(Convert.ToInt64(d["resetsAt"]))
                       .ToLocalTime()
                       .ToString("M월 d일 HH:mm") +
                   " 초기화";
        return title + "  ·  " + hint;
    }
    static void Draw()
    {
        stack.Children.Clear();
        for (int i = 0; i < 3; i++)
        {
            if (!enabled[i])
                continue;

            var row = new StackPanel();
            var head = new Grid();
            bool combined = i == 0 && chatEnabled;
            head.Children.Add(Text(combined ? "Codex · ChatGPT" : names[i], 14, 2, true));
            var badge = Text(combined ? "Codex 남은 한도" : "남은 한도", 11, 3, false);
            badge.HorizontalAlignment = HorizontalAlignment.Right;
            head.Children.Add(badge);
            row.Children.Add(head);
            var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0),
                                        Height = 23 };
            string tip = names[i] + "\n";
            if (data[i] != null)
            {
                for (int j = 0; j < 2; j++)
                {
                    string key = j == 0 ? "primary" : "secondary";
                    if (!data[i].ContainsKey(key) || !Valid(data[i][key] as D))
                        continue;
                    if (line.Children.Count > 0)
                        line.Children.Add(new Border { Width = 1, Height = 13, Background = Ink(6),
                                                       Margin = i == 0 ? new Thickness(4, 0, 5, 0)
                                                                       : new Thickness(0, 0, 12, 0) });
                    tip += Gauge(line, data[i].ContainsKey(key) ? data[i][key] as D : null, j, i) + "\n";
                }
                if (line.Children.Count == 1 && i == 2)
                {
                    var single = data[i].ContainsKey("secondary") ? data[i]["secondary"] as D : null;
                    if (single != null && single.ContainsKey("hint"))
                        line.Children.Add(Text(
                            Convert.ToString(single["hint"]).Replace("월 ", "/").Replace("일", ""), 11, 3, false));
                }
                tip += stamp[i] + " 확인";
                if (plans[i].failures > 0)
                {
                    badge.Text = "이전 값 · 재시도 중";
                    tip += "\n최근 조회 실패 · 마지막 성공 값";
                }
            }
            else
            {
                var txt = Text(msg[i] == "로그인 필요" ? "" : msg[i], 11, 3, false);
                line.Children.Add(txt);
                tip += msg[i];
                if (i != 0 && !busy[i])
                {
                    int id = i;
                    var link = Text("   로그인 ↗", 12, 4, true);
                    link.Cursor = System.Windows.Input.Cursors.Hand;
                    link.MouseLeftButtonDown += (s, e) =>
                    {
                        e.Handled = true;
                        Login(id);
                    };
                    line.Children.Add(link);
                }
            }
            row.ToolTip = tip + "\n드래그로 이동 · 우클릭으로 설정";
            ToolTipService.SetInitialShowDelay(row, 300);
            if (i != 0 && data[i] == null)
            {
                head.Children.Remove(badge);
                line.HorizontalAlignment = HorizontalAlignment.Right;
                line.Margin = new Thickness(0);
                head.Children.Add(line);
            }
            else
                row.Children.Add(line);
            if (i == 0)
                CombinedSlot(row);
            else ConversationRows(row, localDecks[i], localRows[i].ToArray());
            AddCard(row);
        }
        RenderChats();
        w.UpdateLayout();
        Fit();
    }
    static void Fit()
    {
        var a = SystemParameters.WorkArea;
        w.Top = Math.Max(a.Top, Math.Min(w.Top, a.Bottom - w.ActualHeight));
        w.Left = Math.Max(a.Left, Math.Min(w.Left, a.Right - w.ActualWidth));
    }
    static async void Refresh(int i)
    {
        if (!enabled[i] || busy[i])
            return;
        busy[i] = true;
        DateTime request = DateTime.UtcNow;
        plans[i].Begin(request);
        if (data[i] == null && plans[i].failures == 0) { msg[i] = "조회 중…"; Draw(); }
        bool success = false;
        try
        {
            D r = await Task.Run(() => Fetch(i));
            bool ok = false;
            foreach (var k in new[] { "primary", "secondary" })
                if (r.ContainsKey(k) && Valid(r[k] as D))
                {
                    Left((D)r[k]);
                    ok = true;
                }
            success = ok;
            if (i == 0 && lastQuota > request) return;
            if (i == 0 && ok) lastQuota = request;
            if (ok) data[i] = r;
            if (ok) stamp[i] = DateTime.Now.ToString("HH:mm:ss");
            msg[i] = ok ? "연결됨" : i == 1 ? "Claude 초기 설정 확인" : "한도 정보 없음";
        }
        catch (UnauthorizedAccessException)
        {
            data[i] = null;
            msg[i] = "로그인 필요";
        }
        catch (Exception)
        {
            msg[i] = i == 0 ? "Codex 연결 확인" : "연결 확인";
        }
        finally
        {
            plans[i].Finish(DateTime.UtcNow, success || (i == 0 && lastQuota > request), i == 1 ? 60 : 30);
            busy[i] = false;
            Draw();
        }
    }
    static void All()
    {
        RefreshCredits();
        for (int i = 0; i < 3; i++)
            Refresh(i);
    }
    static async void Login(int i)
    {
        try
        {
            using (var p =
                       Process.Start(Start(i == 1 ? claude : agy,
                                           i == 1 && msg[1] != "Claude 초기 설정 확인" ? "auth login" : "", true)))
            {
                await Task.Run(() => p.WaitForExit());
            }
            Refresh(i);
        }
        catch
        {
            MessageBox.Show("로그인 도구를 실행할 수 없습니다.");
        }
    }
    static void Save()
    {
        try
        {
            File.WriteAllLines(
                file, new[] { w.Left.ToString(), w.Top.ToString(), theme.ToString(), String.Join(",", enabled) });
        }
        catch
        {
        }
    }
    static MenuItem Item(ItemsControl parent, string label, Action a)
    {
        var m = new MenuItem { Header = label };
        parent.Items.Add(m);
        if (a != null)
            m.Click += delegate
            {
                a();
            };
        return m;
    }
    static void Menu()
    {
        var menu = new ContextMenu();
        w.ContextMenu = menu;
        Controls(menu);
        Item(menu, "전체 대화 완료 알림 (소리 · 팝업)", delegate {
            notifyBaze = !notifyBaze;
            SaveOptions();
            Menu();
        }).IsChecked = notifyBaze;
        Item(menu, "완료 알림 미리보기", delegate {
            NotifyChat("BAZE", new Chat { title = "인사 나누기" });
        }).IsEnabled = notifyBaze;
        Item(menu, "Antigravity 완료 알림 연결", ConfigureAgentHook).IsEnabled = !agentHook;
        var agents = Item(menu, "표시할 에이전트", null);
        for (int i = 0; i < 3; i++)
        {
            int id = i;
            var m = Item(agents, names[i], delegate {
                enabled[id] = !enabled[id];
                if (id > 0 && !enabled[id]) { localRows[id].Clear(); localDecks[id].Hide(); }
                data[id] = null;
                Menu();
                Draw();
                Save();
                Refresh(id);
            });
            m.IsChecked = enabled[i];
            m.IsEnabled = !enabled[i] || baze || chatEnabled || Array.FindAll(enabled, x => x).Length > 1;
        }
        Item(agents, "ChatGPT", () => Toggle(4)).IsChecked = chatEnabled;
        Item(agents, "BAZE", () => Toggle(2)).IsChecked = baze;
        var themes = Item(menu, "색상 설정", null);
        for (int i = 0; i < colors.Length; i++)
        {
            int id = i;
            Item(themes, colors[i][0], delegate {
                theme = id;
                Menu();
                Draw();
                Save();
            }).IsChecked = theme == i;
        }
        var login = Item(menu, "계정 연결", null);
        for (int i = 1; i < 3; i++)
        {
            int id = i;
            Item(login, names[i] + " 로그인", delegate {
                enabled[id] = true;
                Menu();
                Draw();
                Save();
                Login(id);
            });
        }
        Item(login, "BAZE 크레딧 연결", ConfigureBazeCredits);
        Item(login, "BAZE 저장 키 삭제", RemoveBazeKey).IsEnabled = File.Exists(BazeKeyPath());
        Item(login, "Claude Code 초기 설정 열기", delegate {
            try
            {
                Process.Start(Start(claude, "", true));
            }
            catch
            {
                MessageBox.Show("Claude Code를 실행할 수 없습니다.");
            }
        });
        menu.Items.Add(new Separator());
        Item(menu, "새로고침",
             () =>
             {
                 All();
                 CheckGeneral();
                 Poll();
                 Browser();
             });
        var linkStatus = Item(menu, "브라우저 확장 연결 설정", ConfigureBridge);
        var bazeStatus = Item(menu, "", null);
        bazeStatus.IsEnabled = false;
        menu.Opened += delegate {
            linkStatus.Header = BridgeLabel();
            bazeStatus.Visibility = baze ? Visibility.Visible : Visibility.Collapsed;
            bazeStatus.Header = BazeStatus();
        };
        Item(menu, "위젯 종료", () => w.Close());
    }
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == BridgeOrigin) { Relay(); return; }
        if (args.Length == 1 && args[0] == "--agy-stop") { RelayAgentStop(); return; }
        bool first;
        using (var mutex = new System.Threading.Mutex(true, @"Local\AgentFloatV14", out first))
        {
            if (!first)
                return;
            var app = new Application();
            w = (Window)XamlReader.Parse(
                @"<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Title='체크토큰 · " +
                @"CheckToken' WindowStyle='None' AllowsTransparency='True' Background='Transparent' " +
                @"ResizeMode='NoResize' ShowInTaskbar='False' ShowActivated='False' Topmost='True' " +
                @"SizeToContent='WidthAndHeight' FontFamily='Malgun Gothic'>" +
                @"<ScrollViewer VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' " +
                @"Focusable='False'><StackPanel Name='rows' " +
                @"Margin='8,8,8,0'/></ScrollViewer></Window>");
            stack = Get<StackPanel>("rows");
            Directory.CreateDirectory(dir);
            var area = SystemParameters.WorkArea;
            ((ScrollViewer)w.Content).MaxHeight = area.Height;
            w.Left = area.Right - 286;
            w.Top = area.Bottom - 110;
            try
            {
                var pos = File.ReadAllLines(
                    File.Exists(file) ? file : Path.Combine(Path.GetDirectoryName(dir), "CodexFloat.position"));
                w.Left = double.Parse(pos[0]);
                w.Top = double.Parse(pos[1]);
                if (pos.Length >= 4)
                {
                    theme = Math.Max(0, Math.Min(colors.Length - 1, int.Parse(pos[2])));
                    var a = Array.ConvertAll(pos[3].Split(','), bool.Parse);
                    if (a.Length == 3)
                        enabled = a;
                }
            }
            catch
            {
            }
            w.MouseLeftButtonDown += delegate
            {
                try
                {
                    w.DragMove();
                    Save();
                }
                catch
                {
                }
            };
            Menu();
            var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            clock.Tick += delegate
            {
                ClockTick();
            };
            clock.Start();
            Options();
            if (!baze && !chatEnabled && !Array.Exists(enabled, x => x))
                enabled[0] = true;
            Menu();
            w.Loaded += delegate
            {
                Draw();
                All();
                Monitor();
                if (args.Length == 1 && args[0] == "--connect-baze")
                    w.Dispatcher.BeginInvoke(new Action(ConfigureBazeCredits));
            };
            app.Run(w);
        }
    }
}
