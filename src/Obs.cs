using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

// OBS Studio through its own WebSocket server. Everything stays on this computer.
public class Obs
{
    public class Now { public bool Recording; public string Scene = ""; public string[] Scenes = new string[0]; }
    public const string Off = "neběží", Closed = "zapni v něm WebSocket server";

    public volatile Now State; // null = no connection
    public volatile string Status = Off;
    public event Action Changed;
    public event Action<string> Failed;

    readonly string file; readonly object gate = new object(); readonly CancellationTokenSource stop = new CancellationTokenSource(); readonly Thread thread;
    volatile ClientWebSocket socket;

    // the port and password are read from OBS's own settings each time, so nobody has to copy them and KEYMIGO never stores them
    public Obs(string settings) { file = settings; thread = new Thread(Loop) { IsBackground = true }; }
    public static string Settings { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"obs-studio\plugin_config\obs-websocket\config.json"); } }
    public void Start() { thread.Start(); }
    public void Stop() { stop.Cancel(); thread.Join(2000); }

    Dictionary<string, object> Config() { return Map(new JavaScriptSerializer().DeserializeObject(File.ReadAllText(file))); }
    public bool Allowed { get { try { return (bool)Config()["server_enabled"]; } catch (Exception) { return false; } } }

    void Loop()
    {
        do
        {
            try
            {
                if (Process.GetProcessesByName("obs64").Length == 0) Report(null, Off);
                else if (!Allowed) Report(null, Closed);
                else Talk();
            }
            catch (Exception) { if (!stop.IsCancellationRequested) Report(null, "nejde připojit"); }
            socket = null;
        } while (!stop.Token.WaitHandle.WaitOne(2000));
    }

    void Talk()
    {
        var set = Config(); object asked;
        using (var ws = new ClientWebSocket())
        {
            ws.Options.Proxy = null;
            using (var late = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
            {
                late.CancelAfter(5000); ws.ConnectAsync(new Uri("ws://127.0.0.1:" + set["server_port"]), late.Token).Wait();
                var me = new Dictionary<string, object> { { "rpcVersion", 1 }, { "eventSubscriptions", 2 | 4 | 64 } }; // scene collections, scenes, recording
                if (Map(Read(ws, late.Token)["d"]).TryGetValue("authentication", out asked)) me["authentication"] = Answer((string)set["server_password"], (string)Map(asked)["salt"], (string)Map(asked)["challenge"]);
                Send(ws, 1, me); Read(ws, late.Token);
            }
            socket = ws; Ask("GetRecordStatus"); Ask("GetSceneList"); bool? recording = null; string scene = null; string[] scenes = null;
            while (true)
            {
                var m = Read(ws, stop.Token); var d = Map(m["d"]); int op = (int)m["op"]; object more; string what = (string)d[op == 5 ? "eventType" : "requestType"];
                var x = Map(d.TryGetValue(op == 5 ? "eventData" : "responseData", out more) ? more : null);
                if (op == 7 && !(bool)Map(d["requestStatus"])["result"]) { var f = Failed; if (f != null && !what.StartsWith("Get")) f(what == "SetCurrentProgramScene" ? "Tuhle scénu v OBS nevidím." : "OBS nahrávání nespustilo."); continue; }
                if (what == "GetRecordStatus" || what == "RecordStateChanged") recording = (bool)x["outputActive"];
                else if (what == "CurrentProgramSceneChanged") scene = (string)x["sceneName"];
                else if (what == "GetSceneList") { scene = x["currentProgramSceneName"] as string ?? ""; scenes = ((object[])x["scenes"]).Select(Map).OrderByDescending(s => Convert.ToInt32(s["sceneIndex"])).Select(s => (string)s["sceneName"]).ToArray(); }
                else if (what == "SceneListChanged" || what == "SceneNameChanged" || what == "CurrentSceneCollectionChanged") { Ask("GetSceneList"); continue; }
                else continue;
                if (recording != null && scenes != null) Report(new Now { Recording = recording.Value, Scene = scene, Scenes = scenes }, "připojeno");
            }
        }
    }

    // the answer proves the password without sending it
    public static string Answer(string password, string salt, string challenge)
    {
        using (var sha = SHA256.Create()) { Func<string, string> hash = t => Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(t))); return hash(hash(password + salt) + challenge); }
    }

    public void Record() { Ask("ToggleRecord"); }
    public void Show(string scene) { Ask("SetCurrentProgramScene", new Dictionary<string, object> { { "sceneName", scene } }); }
    void Ask(string what, Dictionary<string, object> data = null)
    {
        var ws = socket; if (ws == null) return;
        ThreadPool.QueueUserWorkItem(delegate { try { lock (gate) Send(ws, 6, new Dictionary<string, object> { { "requestType", what }, { "requestId", what }, { "requestData", data ?? new Dictionary<string, object>() } }); } catch (Exception) { } }); // the reading side notices a lost connection
    }

    static void Send(ClientWebSocket ws, int op, object d)
    {
        var b = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "op", op }, { "d", d } }));
        using (var late = new CancellationTokenSource(2000)) ws.SendAsync(new ArraySegment<byte>(b), WebSocketMessageType.Text, true, late.Token).Wait();
    }
    static Dictionary<string, object> Read(ClientWebSocket ws, CancellationToken until)
    {
        var part = new ArraySegment<byte>(new byte[16384]);
        using (var all = new MemoryStream())
            while (true)
            {
                var r = ws.ReceiveAsync(part, until).Result; if (r.MessageType == WebSocketMessageType.Close) throw new IOException("closed"); // a wrong password ends here too
                all.Write(part.Array, 0, r.Count); if (r.EndOfMessage) return Map(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(Encoding.UTF8.GetString(all.ToArray())));
            }
    }
    static Dictionary<string, object> Map(object o) { return o as Dictionary<string, object> ?? new Dictionary<string, object>(); }

    void Report(Now n, string status) { if (n == null && State == null && status == Status) return; State = n; Status = status; var c = Changed; if (c != null) c(); }
}
