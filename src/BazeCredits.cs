using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using D = System.Collections.Generic.Dictionary<string, object>;

partial class Meter
{
    // Official read-only balance endpoint. Do not send credentials to a caller-provided host.
    const string BazeCreditsUrl = "https://api.baze.co/v1/gateway/credits/";
    static bool bazeConfiguring;
    static int bazeCredentialGeneration;
    class BazeCreditException : Exception
    {
        public readonly bool Unauthorized;
        public readonly bool TryOtherHeader;
        public BazeCreditException(string message, bool unauthorized = false, bool tryOtherHeader = false) : base(message)
        {
            Unauthorized = unauthorized;
            TryOtherHeader = tryOtherHeader;
        }
    }
    static string BazeKeyPath() { return Path.Combine(dir, "baze-credit-key.dpapi"); }
    static string BazeKey(string value)
    {
        string key = (value ?? "").Trim();
        if (key.Contains("***") || key.Contains("•••") || key.Contains("…"))
            throw new BazeCreditException("일부가 가려진 키입니다. API Gateway에서 생성 시 복사한 전체 키를 입력하세요.");
        if (key.Length == 0 || key.Length > 1024)
            throw new BazeCreditException("BAZE API 키를 입력하세요.");
        if (key.StartsWith("{") || key.StartsWith("[") || key.StartsWith("\""))
            throw new BazeCreditException("API 키만 입력하세요. JSON 파일의 내용은 넣지 않습니다.");
        foreach (char c in key)
            if (Char.IsWhiteSpace(c) || Char.IsControl(c) || c < 33 || c > 126)
                throw new BazeCreditException("API 키만 입력하세요. JSON이나 줄바꿈은 넣지 않습니다.");
        return key;
    }
    static void SaveBazeKey(string key)
    {
        byte[] raw = Encoding.UTF8.GetBytes(key);
        string tmp = Path.Combine(dir, "baze-credit-" + Guid.NewGuid().ToString("N") + ".dpapi");
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(tmp, ProtectedData.Protect(raw, null, DataProtectionScope.CurrentUser));
            if (File.Exists(BazeKeyPath())) File.Replace(tmp, BazeKeyPath(), null);
            else File.Move(tmp, BazeKeyPath());
        }
        finally
        {
            Array.Clear(raw, 0, raw.Length);
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }
    static string ReadBazeKey()
    {
        if (File.Exists(BazeKeyPath()))
        {
            byte[] clear = null;
            try
            {
                var info = new FileInfo(BazeKeyPath());
                if (info.Length > 16384) throw new InvalidDataException();
                clear = ProtectedData.Unprotect(File.ReadAllBytes(BazeKeyPath()), null, DataProtectionScope.CurrentUser);
                return BazeKey(Encoding.UTF8.GetString(clear));
            }
            catch (Exception)
            {
                throw new BazeCreditException("저장한 키를 읽을 수 없어요. BAZE API 키를 다시 설정하세요.");
            }
            finally { if (clear != null) Array.Clear(clear, 0, clear.Length); }
        }
        string env = Environment.GetEnvironmentVariable("BAZE_API_KEY");
        return String.IsNullOrWhiteSpace(env) ? null : BazeKey(env);
    }
    static string BazeAuthError(Stream stream, out bool tryOtherHeader)
    {
        tryOtherHeader = false;
        // Only display known reason codes. Never echo response text or credentials.
        try
        {
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                var buffer = new char[8193];
                int count = reader.ReadBlock(buffer, 0, buffer.Length);
                if (count > 8192) return BazeHttpError(401);
                var body = new JavaScriptSerializer { MaxJsonLength = 8192, RecursionLimit = 8 }
                    .Deserialize<D>(new string(buffer, 0, count));
                object detail, data;
                if (body == null || !body.TryGetValue("detail", out detail) || !(detail is D))
                    return BazeHttpError(401);
                ((D)detail).TryGetValue("data", out data);
                switch (data is D ? S((D)data, "reason") : "")
                {
                    case "disabled": return "비활성화된 키입니다. BAZE API Gateway에서 키를 다시 켜세요.";
                    case "admin_disabled":
                    case "auto_disabled": return "조직 정책으로 키가 비활성화됐어요. 조직 관리자에게 활성화를 요청하세요.";
                    case "expired": return "키가 만료됐어요. BAZE API Gateway에서 재발급한 키를 입력하세요.";
                    case "revoked": return "해지된 키입니다. BAZE API Gateway에서 새 키를 생성하세요.";
                    case "held": return "BAZE 보안 검토 중인 키입니다. 검토 완료 후 다시 시도하세요.";
                    case "rejected": return "BAZE 보안 검토에서 거절된 키입니다. BAZE 지원팀에 문의하세요.";
                }
                if (S((D)detail, "message") == "authentication_error - Invalid API key")
                {
                    tryOtherHeader = true;
                    return "BAZE가 이 키를 인식하지 못했습니다(401). API Gateway에서 키 상태와 마지막 사용 시각을 확인하세요.";
                }
            }
        }
        catch (Exception) { return BazeHttpError(401); }
        return BazeHttpError(401);
    }
    static string BazeHttpError(int status)
    {
        if (status == 401) return "BAZE 인증 실패(401). API Gateway에서 키 활성화 상태와 만료일을 확인하고 키 원문만 입력하세요.";
        if (status == 403) return "이 키의 크레딧 조회 권한을 확인하세요.";
        if (status == 429) return "BAZE 조회 제한에 도달했어요. 잠시 후 다시 확인합니다.";
        if (status >= 500) return "BAZE 서버 응답 오류입니다. 잠시 후 다시 확인합니다.";
        return "크레딧 조회에 실패했어요. BAZE 연결 상태를 확인하세요.";
    }
    static D ValidateBazeCredits(D result)
    {
        if (S(result, "object") != "credit_balance") throw new InvalidDataException();
        foreach (string name in new[] { "monthly_allocated", "org_granted", "purchased", "total" })
        {
            object group;
            if (!result.TryGetValue(name, out group) || !(group is D)) throw new InvalidDataException();
            foreach (string field in new[] { "quota", "used", "remaining" })
            {
                object value;
                if (!((D)group).TryGetValue(field, out value) || value == null || value is bool)
                    throw new InvalidDataException();
                // Validate before saving a new key or replacing the last good snapshot.
                Convert.ToDecimal(value, System.Globalization.CultureInfo.InvariantCulture);
            }
        }
        return result;
    }
    static HttpWebRequest CreateBazeRequest(string key, bool useBearer)
    {
        // Legacy .NET Framework defaults can restrict this executable to SSL 3.0 and TLS 1.0.
        if (ServicePointManager.SecurityProtocol != SecurityProtocolType.SystemDefault &&
            (ServicePointManager.SecurityProtocol & SecurityProtocolType.Tls12) == 0)
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        var request = (HttpWebRequest)WebRequest.Create(BazeCreditsUrl);
        request.Method = "GET";
        request.Accept = "application/json";
        if (useBearer)
            request.Headers[HttpRequestHeader.Authorization] = "Bearer " + BazeKey(key);
        else
            request.Headers["x-api-key"] = BazeKey(key);
        request.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        request.AllowAutoRedirect = false;
        request.Timeout = 12000;
        request.ReadWriteTimeout = 12000;
        return request;
    }
    static volatile bool preferBearer = true;
    static D QueryBazeCredits(string key)
    {
        bool bearer = preferBearer;
        try { return ReadBazeResponse(CreateBazeRequest(key, bearer)); }
        catch (BazeCreditException error)
        {
            if (!error.TryOtherHeader) throw;
        }
        D result = ReadBazeResponse(CreateBazeRequest(key, !bearer));
        preferBearer = !bearer;
        return result;
    }
    static D ReadBazeResponse(HttpWebRequest request)
    {
        try
        {
            using (var response = (HttpWebResponse)request.GetResponse())
            {
                if (response.StatusCode != HttpStatusCode.OK)
                    throw new BazeCreditException(BazeHttpError((int)response.StatusCode));
                using (var stream = response.GetResponseStream())
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    var result = new StringBuilder();
                    char[] buffer = new char[4096];
                    int n;
                    while ((n = reader.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        if (result.Length + n > 65536) throw new InvalidDataException();
                        result.Append(buffer, 0, n);
                    }
                    return ValidateBazeCredits(new JavaScriptSerializer { MaxJsonLength = 65536,
                        RecursionLimit = 12 }.Deserialize<D>(result.ToString()));
                }
            }
        }
        catch (WebException ex)
        {
            if (ex.Status == WebExceptionStatus.SecureChannelFailure || ex.Status == WebExceptionStatus.TrustFailure)
                throw new BazeCreditException("BAZE 보안 연결에 실패했어요. Windows 날짜와 시간, 인증서 설정을 확인하세요.");
            if (ex.Status == WebExceptionStatus.NameResolutionFailure)
                throw new BazeCreditException("BAZE 서버 주소를 찾을 수 없어요. DNS 설정을 확인하세요.");
            if (ex.Status == WebExceptionStatus.Timeout)
                throw new BazeCreditException("BAZE 서버 응답 시간이 초과됐어요. 잠시 후 다시 시도하세요.");
            using (var response = ex.Response as HttpWebResponse)
            {
                if (response != null && response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    bool tryOtherHeader;
                    string message = BazeAuthError(response.GetResponseStream(), out tryOtherHeader);
                    throw new BazeCreditException(message, true, tryOtherHeader);
                }
                throw new BazeCreditException(response == null ? "BAZE 서버에 연결할 수 없어요. 인터넷 연결을 확인하세요."
                    : BazeHttpError((int)response.StatusCode));
            }
        }
        catch (BazeCreditException) { throw; }
        catch (Exception) { throw new BazeCreditException("BAZE 크레딧 응답 형식을 확인할 수 없어요."); }
    }
    static D Credits()
    {
        string key = ReadBazeKey();
        if (key != null) return QueryBazeCredits(key);
        // Compatibility for users already connected using the original CLI.
        string node = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"nodejs\node.exe");
        string cli = @"baze-tools\node_modules\@mindlogic-ai\baze\dist\index.js";
        if (!File.Exists(node) || !File.Exists(Path.Combine(dir, cli)))
            throw new BazeCreditException("BAZE API 키 설정이 필요해요. 우클릭 → 계정 연결 → BAZE 크레딧 연결.");
        try { return ValidateBazeCredits(Run(node, cli + " credits --json")); }
        catch (Exception) { throw new BazeCreditException("기존 BAZE CLI 연결을 확인하거나 API 키를 직접 설정하세요."); }
    }
    static string PromptBazeKey(string error)
    {
        var dialog = new Window { Title = "BAZE 크레딧 연결", Width = 400, SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Topmost = true, ShowInTaskbar = false, FontFamily = new System.Windows.Media.FontFamily("Malgun Gothic") };
        var panel = new StackPanel { Margin = new Thickness(20) };
        dialog.Content = panel;
        panel.Children.Add(new TextBlock { Text = "BAZE API 키", FontSize = 18, FontWeight = FontWeights.SemiBold });
        panel.Children.Add(new TextBlock { Text = "BAZE 웹사이트의 API Gateway에서 발급받은 키를 붙여넣으세요. JSON 파일과 Node.js 설치는 필요하지 않습니다. 키는 연결 확인 후 현재 Windows 사용자 계정으로 암호화하여 저장합니다.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 12) });
        var input = new PasswordBox { Height = 33, MaxLength = 1024, Padding = new Thickness(6),
            Margin = new Thickness(0, 0, 0, 12) };
        panel.Children.Add(input);
        var note = new TextBlock { Text = File.Exists(BazeKeyPath()) ? "새 키 연결에 성공하면 기존 저장 키를 교체합니다." : "API 키는 채팅이나 GitHub에 올리지 마세요.",
            TextWrapping = TextWrapping.Wrap, Foreground = System.Windows.Media.Brushes.DimGray, Margin = new Thickness(0, 0, 0, 12) };
        panel.Children.Add(note);
        if (error != null)
        {
            note.Text = error;
            note.Foreground = System.Windows.Media.Brushes.Firebrick;
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "취소", Width = 74, Height = 32, IsCancel = true, Margin = new Thickness(0, 0, 8, 0) };
        var connect = new Button { Content = "연결 확인", Width = 104, Height = 32, IsDefault = true, IsEnabled = false };
        input.PasswordChanged += delegate { connect.IsEnabled = input.SecurePassword.Length > 0; };
        connect.Click += delegate { dialog.DialogResult = true; };
        buttons.Children.Add(cancel); buttons.Children.Add(connect); panel.Children.Add(buttons);
        dialog.Loaded += delegate { input.Focus(); };
        bool? accepted = dialog.ShowDialog();
        string key = accepted == true ? input.Password : null;
        input.Clear();
        return key;
    }
    static async void ConfigureBazeCredits()
    {
        if (bazeConfiguring) return;
        bazeConfiguring = true;
        try
        {
            string error = null;
            string key;
            D result;
            while (true)
            {
                string raw = PromptBazeKey(error);
                if (raw == null) return;
                try
                {
                    key = BazeKey(raw);
                    result = await Task.Run(() => QueryBazeCredits(key));
                    break;
                }
                catch (BazeCreditException ex) { error = ex.Message; }
            }
            SaveBazeKey(key);
            bazeCredentialGeneration++;
            SetBalance(result);
            plans[3] = new RefreshPlan { due = DateTime.UtcNow.AddSeconds(15) };
            baze = true;
            SaveOptions(); Menu(); Draw();
            MessageBox.Show("BAZE 크레딧 연결에 성공했습니다. 잔액은 작업 변화 시와 15초마다 갱신합니다.", "체크토큰");
        }
        catch (BazeCreditException e) { MessageBox.Show(e.Message, "BAZE 크레딧 연결"); }
        catch (Exception) { MessageBox.Show("BAZE 연결 설정을 저장하지 못했습니다. 기존 설정은 가능한 한 유지합니다.", "BAZE 크레딧 연결"); }
        finally { bazeConfiguring = false; }
    }
    static void RemoveBazeKey()
    {
        if (bazeConfiguring || !File.Exists(BazeKeyPath())) return;
        if (MessageBox.Show("이 위젯에 저장된 API 키를 삭제할까요? BAZE 서버의 키와 기존 CLI/환경변수 연결은 변경하지 않습니다.",
            "BAZE 저장 키 삭제", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        try
        {
            File.Delete(BazeKeyPath());
            bazeCredentialGeneration++;
            bazeUnauthorized = false;
            creditData = null; balance = "연결 확인"; creditTime = ""; creditTip = "BAZE 크레딧 연결을 확인하세요.";
            plans[3] = new RefreshPlan();
            Menu(); Draw(); RefreshCredits();
        }
        catch (Exception) { MessageBox.Show("저장 키를 삭제하지 못했습니다.", "BAZE 저장 키 삭제"); }
    }
}
