using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// Direct messages in Discord through its own local interface. Only the kind of the channel is used, the text of a message is dropped at once.
// Discord lets in only an application from its developer portal, and until Discord approves it, only for the people who own or test it. So everybody makes their own and gives KEYMIGO its number.
public class Discord
{
    public static bool Valid(string id) { return id != null && id.Length >= 17 && id.Length <= 20 && id.All(c => c >= '0' && c <= '9'); }
    public const string Off = "neběží", Near = "připojuji se", Ready = "připojeno";
    public static bool Is(Btn k) { return k.Type == "run" && k.Target.IndexOf("discord", StringComparison.OrdinalIgnoreCase) >= 0; }

    public volatile string Status = Off;
    public event Action Changed;          // the status
    public event Action<int> Came;        // a notification, with the type of its channel: 1 = one person
    public const int Person = 1;

    readonly string app, keyFile; readonly CancellationTokenSource stop = new CancellationTokenSource(); readonly Thread thread; int asked; readonly Queue<object> waiting = new Queue<object>(); // channels of notifications
    public Discord(string application, string file) { app = application; keyFile = file; thread = new Thread(Loop) { IsBackground = true }; }
    public void Start() { thread.Start(); }
    public void Stop() { stop.Cancel(); thread.Join(2000); }

    void Loop()
    {
        int rest;
        do
        {
            rest = 5000;
            try { if (!Runs()) Report(Off); else { if (Status == Off) Report(Near); Talk(); } }
            catch (Denied e) { Report(Lang.T("nepovolil to (") + e.Message + Lang.T("), zaškrtni to znovu")); return; } // never ask again by itself
            catch (Exception e) { if (!stop.IsCancellationRequested) Report(e is Refused || e is WebException ? Lang.T("nejde připojit (") + e.Message + ")" : Runs() ? Near : Off); if (e is Refused || e is WebException) rest = 60000; }
        } while (!stop.Token.WaitHandle.WaitOne(rest));
    }
    static bool Runs() { return Process.GetProcessesByName("Discord").Length > 0; }
    class Refused : Exception { public Refused(string why) : base(why) { } }
    class Denied : Exception { public Denied(string why) : base(why) { } }

    void Talk()
    {
        using (var pipe = new NamedPipeClientStream(".", "discord-ipc-0", PipeDirection.InOut, PipeOptions.Asynchronous))
        {
            pipe.Connect(0); waiting.Clear(); Write(pipe, 0, new Dictionary<string, object> { { "v", 1 }, { "client_id", app } }); Read(pipe, 90); // Discord answers two greetings in half a minute, the next ones wait; giving up early only makes the queue longer
            string key = Renew(); if (key == null) key = Permission(pipe);
            Ask(pipe, "AUTHENTICATE", null, 15, "access_token", key); Ask(pipe, "SUBSCRIBE", "NOTIFICATION_CREATE", 15); Report(Ready);
            while (true)
            {
                if (waiting.Count == 0) { Note(Read(pipe, -1)); continue; }
                int type; try { type = Convert.ToInt32(Ask(pipe, "GET_CHANNEL", null, 10, "channel_id", waiting.Dequeue())["type"]); } catch (Refused) { continue; } // a channel Discord does not talk about
                var c = Came; if (c != null) c(type);
            }
        }
    }

    // the window in Discord that asks the user; PKCE, so there is no secret to keep
    string Permission(Stream pipe)
    {
        var random = new byte[32]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(random); string proof = Url(random), challenge; using (var sha = SHA256.Create()) challenge = Url(sha.ComputeHash(Encoding.ASCII.GetBytes(proof)));
        Report(Lang.T("čeká na povolení"));
        try
        {
            var a = Ask(pipe, "AUTHORIZE", null, 300, "client_id", app, "scopes", new[] { "rpc", "rpc.notifications.read" }, "code_challenge", challenge, "code_challenge_method", "S256");
            return Keys("grant_type=authorization_code&code=" + Uri.EscapeDataString((string)a["code"]) + "&code_verifier=" + proof + "&redirect_uri=" + Uri.EscapeDataString("http://localhost"));
        }
        catch (WebException e) { throw new Denied(Why(e)); } catch (Refused e) { throw new Denied(e.Message); } catch (IOException) { throw new Denied(Lang.T("bez odpovědi")); }
    }
    string Renew()
    {
        if (!File.Exists(keyFile)) return null;
        try { return Keys("grant_type=refresh_token&refresh_token=" + Uri.EscapeDataString(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(keyFile), null, DataProtectionScope.CurrentUser)))); }
        catch (CryptographicException) { return null; }
        catch (WebException e) { var r = e.Response as HttpWebResponse; if (r == null || (int)r.StatusCode != 400 && (int)r.StatusCode != 401) throw; return null; } // offline is not a reason to ask again
    }
    // what Discord gives for the next time is stored so that only this Windows user can read it
    string Keys(string form)
    {
        var q = (HttpWebRequest)WebRequest.Create("https://discord.com/api/oauth2/token"); q.Method = "POST"; q.ContentType = "application/x-www-form-urlencoded"; q.UserAgent = "KEYMIGO"; q.Timeout = 15000;
        var b = Encoding.ASCII.GetBytes(form + "&client_id=" + app); using (var s = q.GetRequestStream()) s.Write(b, 0, b.Length);
        using (var a = q.GetResponse()) using (var s = new StreamReader(a.GetResponseStream()))
        {
            var k = Map(new JavaScriptSerializer().DeserializeObject(s.ReadToEnd()));
            File.WriteAllBytes(keyFile, ProtectedData.Protect(Encoding.UTF8.GetBytes((string)k["refresh_token"]), null, DataProtectionScope.CurrentUser)); return (string)k["access_token"];
        }
    }
    static string Why(WebException e)
    {
        if (e.Response == null) return e.Status.ToString(); string code = ((int)((HttpWebResponse)e.Response).StatusCode).ToString();
        try { using (var s = new StreamReader(e.Response.GetResponseStream())) { var m = Map(new JavaScriptSerializer().DeserializeObject(s.ReadToEnd())); object x; return code + " " + (m.TryGetValue("error", out x) ? x : "") + " " + (m.TryGetValue("error_description", out x) ? x : ""); } } catch (Exception) { return code; }
    }
    static string Url(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }

    void Note(Dictionary<string, object> m) { object e; if (m.TryGetValue("evt", out e) && e as string == "NOTIFICATION_CREATE") waiting.Enqueue(Map(m["data"])["channel_id"]); }
    // sends a question and waits for its answer; notifications that come in between wait for their turn
    Dictionary<string, object> Ask(Stream pipe, string what, string evt, int seconds, params object[] data)
    {
        string id = (++asked).ToString(); var args = new Dictionary<string, object>(); for (int i = 0; i < data.Length; i += 2) args[(string)data[i]] = data[i + 1];
        var q = new Dictionary<string, object> { { "cmd", what }, { "nonce", id }, { "args", args } }; if (evt != null) q["evt"] = evt; Write(pipe, 1, q);
        while (true)
        {
            var m = Read(pipe, seconds); object nonce; if (!m.TryGetValue("nonce", out nonce) || nonce as string != id) { Note(m); continue; }
            var d = Map(m["data"]); object e; if (m.TryGetValue("evt", out e) && e as string == "ERROR") throw new Refused(what + " " + d["code"] + ": " + d["message"]); return d;
        }
    }
    void Write(Stream pipe, int op, object o)
    {
        var b = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(o)); var all = BitConverter.GetBytes(op).Concat(BitConverter.GetBytes(b.Length)).Concat(b).ToArray(); if (!pipe.WriteAsync(all, 0, all.Length).Wait(3000)) throw new IOException();
    }
    Dictionary<string, object> Read(Stream pipe, int seconds)
    {
        while (true)
        {
            var head = Take(pipe, 8, seconds); int op = BitConverter.ToInt32(head, 0), size = BitConverter.ToInt32(head, 4); if (size < 0 || size > 16 << 20) throw new IOException();
            var m = Map(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(Encoding.UTF8.GetString(Take(pipe, size, 10))));
            if (op == 2) throw new Refused(Lang.T("odmítl spojení: ") + (m.ContainsKey("message") ? m["message"] : "")); if (op == 3) { Write(pipe, 4, m); continue; } if (op == 1) return m;
        }
    }
    byte[] Take(Stream pipe, int count, int seconds)
    {
        var b = new byte[count]; for (int at = 0; at < count; ) { Task<int> t = pipe.ReadAsync(b, at, count - at); if (!t.Wait(seconds < 0 ? -1 : seconds * 1000, stop.Token)) throw new IOException("late"); if (t.Result == 0) throw new IOException("closed"); at += t.Result; } return b;
    }
    static Dictionary<string, object> Map(object o) { return o as Dictionary<string, object> ?? new Dictionary<string, object>(); }
    void Report(string s) { if (s == Status) return; Status = s; var c = Changed; if (c != null) c(); }
}
