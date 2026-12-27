using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using Microsoft.Win32;
using D = System.Collections.Generic.Dictionary<string,object>;

partial class Meter
{
    const string BridgeOrigin = "chrome-extension://ifkjejdpibnnffhifdakblinojkbcpdk/";
    const string Host = "com.checktoken.live";
    static string PipeName() { return "CheckToken.Live." + System.Security.Principal.WindowsIdentity.GetCurrent().User.Value; }
    static string HostFile() { return Path.Combine(dir, Host + ".json"); }
    static void ConfigureBridge()
    {
        var choice = MessageBox.Show("Chrome·Edge용 확장 프로그램을 연결할까요?\n예: 이 사용자 계정에 연결 등록\n아니요: 연결 해제\n취소: 변경 없음",
                                    "체크토큰 · 브라우저 연결", MessageBoxButton.YesNoCancel);
        if (choice == MessageBoxResult.Cancel) return;
        try
        {
            bool add = choice == MessageBoxResult.Yes;
            if (add)
                File.WriteAllText(HostFile(), new JavaScriptSerializer().Serialize(new {
                    name = Host, description = "CheckToken", type = "stdio",
                    path = System.Reflection.Assembly.GetExecutingAssembly().Location,
                    allowed_origins = new[] { BridgeOrigin }
                }), new UTF8Encoding(false));
            foreach (string browser in new[] { @"Google\Chrome", @"Microsoft\Edge" })
            {
                string key = @"Software\" + browser + @"\NativeMessagingHosts\" + Host;
                if (add)
                {
                    using (var k = Registry.CurrentUser.CreateSubKey(key)) k.SetValue("", HostFile());
                }
                else Registry.CurrentUser.DeleteSubKey(key, false);
            }
            if (!add) File.Delete(HostFile());
            if (add) StartBridge();
            MessageBox.Show(add ? "등록했습니다. 브라우저에서 확장 프로그램을 설치한 뒤 대화 탭을 새로고침하세요." : "연결을 해제했습니다.");
        }
        catch (Exception e) { MessageBox.Show(e.Message); }
    }
    static byte[] ReadFrame(BinaryReader reader)
    {
        int count = reader.ReadInt32();
        if (count < 2 || count > 8192) throw new InvalidDataException();
        byte[] bytes = reader.ReadBytes(count);
        if (bytes.Length != count) throw new EndOfStreamException();
        return bytes;
    }
    // Native messaging process. Never start another widget or persist tab events.
    static void Relay()
    {
        try
        {
            using (var reader = new BinaryReader(Console.OpenStandardInput()))
            using (var pipe = new NamedPipeClientStream(".", PipeName(), PipeDirection.Out))
            {
                pipe.Connect(1500);
                using (var writer = new BinaryWriter(pipe))
                    while (true)
                    {
                        var bytes = ReadFrame(reader);
                        writer.Write(bytes.Length);
                        writer.Write(bytes);
                        writer.Flush();
                    }
            }
        }
        catch (IOException) {}
        catch (TimeoutException) {}
        catch (InvalidDataException) {}
        catch (UnauthorizedAccessException) {}
    }
    static string AgentHookPath()
    {
        return Path.Combine(profile, @".gemini\config\hooks.json");
    }
    static bool AgentHookEnabled()
    {
        return File.Exists(AgentHookPath()) && File.ReadAllText(AgentHookPath()).Contains("--agy-stop");
    }
    static void ConfigureAgentHook()
    {
        string file = AgentHookPath();
        try
        {
            var json = new JavaScriptSerializer();
            var config = File.Exists(file) ? json.Deserialize<D>(File.ReadAllText(file)) : new D();
            if (config == null || config.ContainsKey("checktoken"))
            {
                MessageBox.Show("기존 Antigravity 연결 설정을 확인하세요.", "CheckToken");
                return;
            }
            if (MessageBox.Show("Antigravity가 작업을 마치면 CheckToken에 완료 신호를 보내도록 사용자 hooks.json에 Stop 명령을 추가할까요?",
                "Antigravity 완료 알림", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            var exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
            config["checktoken"] = new { Stop = new[] { new {
                type = "command", command = "\"" + exe + "\" --agy-stop", timeout = 5
            } } };
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string tmp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(tmp, json.Serialize(config), new UTF8Encoding(false));
                if (File.Exists(file)) File.Replace(tmp, file, null);
                else File.Move(tmp, file);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
            StartBridge();
            MessageBox.Show("Antigravity에서 새 세션을 시작하면 완료 알림이 적용됩니다.", "CheckToken");
        }
        catch (Exception) { MessageBox.Show("Antigravity 완료 알림 설정을 확인하세요.", "CheckToken"); }
    }
    static byte[] AgentStopFrame(D data)
    {
        Guid id;
        string reason = S(data,"terminationReason");
        if (S(data,"hookEventName") != "Stop" || !Object.Equals(data.ContainsKey("fullyIdle") ? data["fullyIdle"] : null, true)
            || (reason != "NO_TOOL_CALL" && reason != "TERMINAL_STEP_TYPE" && reason != "INJECTED_RESPONSE")
            || !Guid.TryParse(S(data,"conversationId"), out id)) return null;
        return Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(
            new { service = "agy", state = "완료", conversation = id.ToString() }));
    }
    static void RelayAgentStop()
    {
        try
        {
            var json = new JavaScriptSerializer { MaxJsonLength = 1048576, RecursionLimit = 16 };
            using (var input = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8))
            {
                var buffer = new char[json.MaxJsonLength + 1];
                int count = input.ReadBlock(buffer, 0, buffer.Length);
                if (count == 0 || count == buffer.Length) return;
                var bytes = AgentStopFrame(json.Deserialize<D>(new string(buffer, 0, count)));
                if (bytes == null) return;
                using (var pipe = new NamedPipeClientStream(".", PipeName(), PipeDirection.Out))
                {
                    pipe.Connect(300);
                    using (var writer = new BinaryWriter(pipe))
                    {
                        writer.Write(bytes.Length);
                        writer.Write(bytes);
                    }
                }
            }
        }
        catch (Exception) { }
    }
    static bool listening, agentHook;
    static DateTime browserSignal, bazeSignal, bazeHidden, bazeDone;
    static string BazeStatus()
    {
        if (bazeSignal == default(DateTime)) return "BAZE · 탭 신호 대기";
        string status = (DateTime.UtcNow - bazeSignal).TotalSeconds > 35 ? "수신 지연 " : "수신 ";
        return "BAZE · " + status + bazeSignal.ToLocalTime().ToString("HH:mm:ss") +
            (bazeHidden == default(DateTime) ? "" : " · 배경 " + bazeHidden.ToLocalTime().ToString("HH:mm:ss")) +
            (bazeDone == default(DateTime) ? "" : " · 완료 " + bazeDone.ToLocalTime().ToString("HH:mm:ss"));
    }
    static string BridgeLabel()
    {
        if (!File.Exists(HostFile())) return "브라우저 확장 연결 설정";
        if (browserSignal == default(DateTime)) return "브라우저 확장 · 신호 대기";
        return "브라우저 확장 · 마지막 수신 " + browserSignal.ToLocalTime().ToString("HH:mm:ss");
    }
    static void StartBridge()
    {
        try { agentHook = AgentHookEnabled(); } catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        if (listening || (!agentHook && !File.Exists(HostFile()))) return;
        listening = true;
        Task.Run(async delegate {
            while (!w.Dispatcher.HasShutdownStarted)
            {
                try
                {
                    var security = new PipeSecurity();
                    security.SetAccessRuleProtection(true, false);
                    security.AddAccessRule(new PipeAccessRule(System.Security.Principal.WindowsIdentity.GetCurrent().User,
                        PipeAccessRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));
                    var server = new NamedPipeServerStream(PipeName(), PipeDirection.In, 8,
                        PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 8192, 8192, security);
                    try { await Task.Factory.FromAsync(server.BeginWaitForConnection, server.EndWaitForConnection, null); }
                    catch { server.Dispose(); throw; }
                    Receive(server);
                    continue;
                }
                catch { }
                await Task.Delay(1000);
            }
        });
    }
    static void Receive(NamedPipeServerStream pipe)
    {
        Task.Run(delegate {
            try
            {
                using (pipe)
                using (var reader = new BinaryReader(pipe))
                {
                    while (pipe.IsConnected && (agentHook || File.Exists(HostFile())))
                    {
                        var raw = Encoding.UTF8.GetString(ReadFrame(reader));
                        var eventData = new JavaScriptSerializer { RecursionLimit = 4 }.Deserialize<D>(raw);
                        w.Dispatcher.Invoke(new Action(() => {
                            if (S(eventData,"service") == "agy" ? agentHook : File.Exists(HostFile()))
                                ApplyEvent(eventData);
                        }));
                    }
                }
            }
            catch { pipe.Dispose(); }
        });
    }
    static void ApplyEvent(D e)
    {
        if (S(e,"service") == "agy")
        {
            Guid conversation;
            if (enabled[2] && S(e,"state") == "완료" && Guid.TryParse(S(e,"conversation"), out conversation))
                NotifyChat(names[2], new Chat { id = conversation.ToString(), title = "Gemini · " + conversation.ToString("N").Substring(0,8) });
            return;
        }
        browserSignal = DateTime.UtcNow;
        bool b = S(e,"service") == "baze";
        if (b)
        {
            bazeSignal = browserSignal;
            if (e.ContainsKey("hidden") && Object.Equals(e["hidden"], true))
                bazeHidden = browserSignal;
        }
        if (S(e,"state") == "connected") return;
        if (b ? !baze : (!chatEnabled || S(e,"service") != "gpt")) return;
        string path = S(e,"path"), title = S(e,"title"), id;
        if (path.Length > 512 || !path.StartsWith("/") || title.Length > 256) return;
        if (b)
        {
            if (BazeMenu(title) || BazePlaceholder(title)) return;
            id = BazeId(path, title);
        }
        else if (!ChatUrl("https://chatgpt.com" + path, out id)) return;
        string state = S(e,"state");
        if (state != "작업 중" && state != "완료" && !Attention(state)) return;
        DateTime now = DateTime.UtcNow;
        var c = new Chat { id = id, title = Short(title), state = state, start = now, last = now, turn = S(e,"turn") };
        c.finalQuestion = Asking(state) && Object.Equals(e.ContainsKey("finalQuestion") ? e["finalQuestion"] : null, true);
        if (c.title == "") c.title = "제목 미제공";
        c.hiddenTab = e.ContainsKey("hidden") && Object.Equals(e["hidden"], true);
        if (e.ContainsKey("focused") && e["focused"] is bool) c.tabFocused = (bool)e["focused"];
        if (b)
        {
            if (state == "완료") bazeDone = now;
            web = bazeTracker.Push(c, now);
        }
        else general = chatTracker.Push(c, now);
        Redraw();
    }
}
