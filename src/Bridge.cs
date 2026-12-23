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
    static bool listening;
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
        if (listening || !File.Exists(HostFile())) return;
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
                    while (pipe.IsConnected && File.Exists(HostFile()))
                    {
                        var raw = Encoding.UTF8.GetString(ReadFrame(reader));
                        var eventData = new JavaScriptSerializer { RecursionLimit = 4 }.Deserialize<D>(raw);
                        w.Dispatcher.Invoke(new Action(() => { if (File.Exists(HostFile())) ApplyEvent(eventData); }));
                    }
                }
            }
            catch { pipe.Dispose(); }
        });
    }
    static void ApplyEvent(D e)
    {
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
        if (b) id = BazeId(path, title);
        else if (!ChatUrl("https://chatgpt.com" + path, out id)) return;
        string state = S(e,"state");
        if (state != "작업 중" && state != "완료" && !Attention(state)) return;
        DateTime now = DateTime.UtcNow;
        var c = new Chat { id = id, title = Short(title), state = state, start = now, last = now, turn = S(e,"turn") };
        c.finalQuestion = Asking(state) && Object.Equals(e.ContainsKey("finalQuestion") ? e["finalQuestion"] : null, true);
        if (c.title == "") c.title = "제목 미제공";
        if (b)
        {
            if (state == "완료") bazeDone = now;
            web = bazeTracker.Push(c, now);
        }
        else general = chatTracker.Push(c, now);
        Redraw();
    }
}
