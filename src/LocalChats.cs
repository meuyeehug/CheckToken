using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using D = System.Collections.Generic.Dictionary<string,object>;

partial class Meter
{
    static string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static string claudeRoot = Path.Combine(profile, @".claude\projects");
    static string geminiRoot = Path.Combine(profile, @".gemini\antigravity\conversations");
    static List<Chat>[] localRows = { null, new List<Chat>(), new List<Chat>() };
    static Deck[] localDecks = { null, new Deck(), new Deck() };
    static bool localReading;
    static Dictionary<string,Chat> localCache = new Dictionary<string,Chat>();
    static void ClaudeEvent(Chat c, D e)
    {
        string type = S(e,"type");
        if (type == "custom-title" || type == "ai-title")
        {
            string title = Short(S(e,type == "custom-title" ? "customTitle" : "aiTitle"));
            if (title != "") c.title = title;
        }
        if (type == "user")
        {
            c.state = "작업 중";
            if (S(e,"uuid") != "") c.turn = S(e,"uuid");
        }
        if (type != "assistant") return;
        object message;
        if (!e.TryGetValue("message",out message)) return;
        string stop = S(message as D,"stop_reason");
        if (S(e,"isApiErrorMessage") == "True") c.state = "오류";
        else if (stop == "end_turn" || stop == "stop_sequence") c.state = "완료";
        else if (stop == "max_tokens") c.state = "중단";
        else c.state = "작업 중";
    }
    static Chat ClaudeTail(FileInfo file)
    {
        var c = new Chat { id = "claude/" + file.Name, last = file.LastWriteTimeUtc, size = file.Length };
        var js = new JavaScriptSerializer();
        using (var input = new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
        {
            input.Position = Math.Max(0,file.Length - 262144);
            using (var reader = new StreamReader(input))
            {
                if (input.Position > 0) reader.ReadLine();
                string line;
                while ((line=reader.ReadLine()) != null)
                    try { ClaudeEvent(c,js.Deserialize<D>(line)); } catch (Exception) {}
            }
        }
        if (c.title == "") c.title = "Claude · " + file.Name.Substring(0,Math.Min(8,file.Name.Length));
        return c;
    }
    static List<Chat> LocalRows(int i, DateTime now)
    {
        var result = new List<Chat>();
        string root = i == 1 ? claudeRoot : geminiRoot;
        if (!Directory.Exists(root)) return result;
        var sources = i == 1 ? new DirectoryInfo(root).EnumerateDirectories()
            .Where(x=> !x.Name.EndsWith("-AgentFloat",StringComparison.OrdinalIgnoreCase))
            .SelectMany(x=>x.EnumerateFiles("*.jsonl")) : new DirectoryInfo(root).EnumerateFiles("*.db");
        foreach (var file in sources)
        {
            try
            {
                DateTime time = file.LastWriteTimeUtc;
                if (i==2)
                {
                    var wal = new FileInfo(file.FullName + "-wal");
                    if (wal.Exists && wal.LastWriteTimeUtc > time) time = wal.LastWriteTimeUtc;
                }
                if (time < now.AddMinutes(-12)) continue;
                Chat c;
                if (!localCache.TryGetValue(file.FullName,out c) || c.last != time || c.size != file.Length)
                {
                    c = i == 1 ? ClaudeTail(file) : new Chat {
                        id = "agy/" + file.Name, title = "Gemini · " + Path.GetFileNameWithoutExtension(file.Name)
                            .Substring(0,Math.Min(8,Path.GetFileNameWithoutExtension(file.Name).Length)),
                        state = "기록 갱신", last = time, size = file.Length };
                    localCache[file.FullName] = c;
                }
                if (c.state != "" && (Running(c) || time > now.AddSeconds(-35))) result.Add(c);
            }
            catch (IOException) {}
            catch (UnauthorizedAccessException) {}
        }
        return result.OrderByDescending(c=>c.last).ToList();
    }
    static async void ScanLocal()
    {
        if (localReading || (!enabled[1] && !enabled[2])) return;
        localReading = true;
        try
        {
            for (int i=1; i<=2; i++)
            {
                if (!enabled[i]) continue;
                int provider = i;
                var rows = await Task.Run(()=>LocalRows(provider,DateTime.UtcNow));
                if (!enabled[i]) continue;
                if (rows.Any(c=>!localRows[i].Any(old=>old.id==c.id && old.last==c.last)))
                    plans[i].Changed(DateTime.UtcNow);
                if (i == 1) AlertLocal(i, localRows[i], rows);
                localRows[i] = rows;
            }
            Redraw();
        }
        catch (IOException) {}
        catch (UnauthorizedAccessException) {}
        finally { localReading = false; }
    }
}
