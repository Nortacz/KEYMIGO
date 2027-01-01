using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

// SteelSeries Sonar through its local, unofficial API. Everything stays on this computer.
// shortcut: only Sonar's normal mixer, add the "stream" routes if Streamer mode is ever used
public class Sonar
{
    public class Channel { public double Volume; public bool Muted; }

    public volatile Dictionary<string, Channel> State; // null = unknown
    public volatile string Status = "hledám";
    public event Action Changed;

    readonly AutoResetEvent wake = new AutoResetEvent(false);
    readonly object gate = new object();
    readonly Dictionary<string, int> turns = new Dictionary<string, int>();
    readonly HashSet<string> toggles = new HashSet<string>();
    readonly Thread thread;
    volatile bool stop;
    string server; Dictionary<string, string> devices;
    readonly List<string> stale = new List<string>(); // channels the SteelSeries GG window still shows the old way, oldest first
    ClientWebSocket news;

    public Sonar() { thread = new Thread(Loop); thread.IsBackground = true; }
    public void Start() { thread.Start(); }
    public void Stop() { stop = true; wake.Set(); thread.Join(2000); }

    // channel names as Sonar uses them: masters, game, chatRender, media, chatCapture (microphone)
    public void Turn(string channel, int steps) { lock (gate) { int n; turns.TryGetValue(channel, out n); turns[channel] = n + steps; } wake.Set(); }
    // two quick presses cancel out
    public void ToggleMute(string channel) { lock (gate) { if (!toggles.Remove(channel)) toggles.Add(channel); } wake.Set(); }

    // never 0: from there Sonar forgets how loud the channels were against each other. The knob mutes at the bottom instead.
    const double Lowest = 0.01;
    public static double Step(double volume, int steps) { return Math.Max(Lowest, Math.Min(1, Math.Round(volume + steps * 0.02, 2))); }

    void Loop()
    {
        while (!stop)
        {
            try
            {
                if (server == null) server = Find();
                if ((string)Get(server + "/mode") != "classic") throw new IOException("je v režimu Streamer, ten apka neumí");
                var now = Read();
                Dictionary<string, int> t; HashSet<string> m;
                lock (gate) { t = new Dictionary<string, int>(turns); m = new HashSet<string>(toggles); turns.Clear(); toggles.Clear(); }
                m.IntersectWith(now.Keys); // a channel this Sonar does not have
                foreach (var p in t)
                {
                    double v = Step(now[p.Key].Volume, p.Value); PutVolume(p.Key, v);
                    bool mute = p.Value < 0 && v == Lowest || p.Value <= 0 && now[p.Key].Muted; // turning up unmutes
                    if (mute != now[p.Key].Muted && !m.Contains(p.Key)) Put(p.Key, "Mute", mute ? "true" : "false");
                }
                foreach (string c in m) Put(c, "Mute", now[c].Muted ? "false" : "true");
                m.UnionWith(t.Keys);
                if (m.Count > 0) { now = Read(); foreach (string c in m) Mark(now, c); }
                Report(now, "připojeno");
                Redraw(now);
            }
            catch (Exception e)
            {
                server = null; devices = null; stale.Clear(); Hush(); // the port changes whenever SteelSeries GG restarts
                lock (gate) { turns.Clear(); toggles.Clear(); } // never replay an old mute press later
                Report(null, e is WebException || e is FileNotFoundException || e is DirectoryNotFoundException ? "neběží, zapni SteelSeries GG" : e.Message);
            }
            wake.WaitOne(1000);
        }
    }

    static IEnumerable<string> Outputs(Dictionary<string, Channel> now) { return now.Keys.Where(c => c != "masters" && c != "chatCapture"); }
    void Mark(Dictionary<string, Channel> now, string channel)
    {
        foreach (string c in channel == "masters" ? Outputs(now) : new[] { channel }) if (!stale.Contains(c)) stale.Add(c);
    }

    // The SteelSeries GG window redraws only after changes that come from Windows, so each changed
    // device goes 0.1 % down there and back through Sonar. Nobody hears it.
    // While the knob turns, one channel per step is enough: the sound comes first.
    void Redraw(Dictionary<string, Channel> now)
    {
        try
        {
            for (bool busy = false; stale.Count > 0 && !busy; )
            {
                string c = stale[0]; stale.RemoveAt(0);
                if (now[c].Volume >= 0.002) Nudge(c, now[c].Volume);
                if (c == "chatCapture" && Read()["masters"].Volume > now["masters"].Volume + 0.0005)
                {
                    // Sonar has just lifted the master to the microphone's volume. Lowering it again scales the channels, so put those back too.
                    PutVolume("masters", now["masters"].Volume);
                    foreach (string o in Outputs(now)) PutVolume(o, now[o].Volume);
                    Mark(now, "masters");
                }
                lock (gate) busy = turns.Count + toggles.Count > 0;
            }
            if (stale.Count == 0) Hush();
        }
        catch (Exception) { devices = null; stale.Clear(); Hush(); } // the volume itself is already set, only the picture in GG stays old
    }

    // nobody reads the news while nothing changes, so do not let Sonar send them
    void Hush() { if (news != null) news.Dispose(); news = null; }

    void Nudge(string channel, double volume)
    {
        if (devices == null)
        {
            var found = new Dictionary<string, string>();
            foreach (var d in (object[])Get(server + "/audioDevices")) if ((bool)In(d, "isVad") && (string)In(d, "dataFlow") == "render") found[(string)In(d, "role")] = (string)In(d, "id");
            devices = found;
        }
        using (var late = new CancellationTokenSource(2000))
        {
            if (news == null) { news = new ClientWebSocket(); news.Options.Proxy = null; news.ConnectAsync(new Uri("ws" + server.Substring(4) + "/sock"), late.Token).Wait(); }
            Guid what = typeof(IVolume).GUID, none = Guid.Empty;
            try
            {
                ((IVolume)((IDevices)new Devices()).GetDevice(devices[channel]).Activate(ref what, 23, IntPtr.Zero)).Set((float)volume - 0.001f, ref none);
                // Sonar needs some 25 ms to notice. Touching the volume before that would pull the channels apart.
                for (var part = new ArraySegment<byte>(new byte[65536]); ; )
                {
                    string text = Encoding.UTF8.GetString(part.Array, 0, news.ReceiveAsync(part, late.Token).Result.Count);
                    if (!text.Contains("SONAR_EVENT_VOLUME_DATA")) continue;
                    var seen = (Dictionary<string, object>)In(new JavaScriptSerializer().DeserializeObject(text), "data", "devices");
                    if (seen.ContainsKey(channel) && Math.Abs(Parse(seen[channel]).Volume - volume + 0.001) < 0.0005) break;
                }
            }
            finally { PutVolume(channel, volume); }
        }
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Devices { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices { void a(); void b(); IDevice GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice { [return: MarshalAs(UnmanagedType.IUnknown)] object Activate(ref Guid what, int context, IntPtr options); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume { void a(); void b(); void c(); void d(); void Set(float level, ref Guid source); }

    void Report(Dictionary<string, Channel> s, string status) { State = s; Status = status; var c = Changed; if (c != null) c(); }

    static string Find()
    {
        string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"SteelSeries\SteelSeries Engine 3\coreProps.json");
        var core = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(file));
        var apps = Get("https://" + core["ggEncryptedAddress"] + "/subApps");
        return (string)In(apps, "subApps", "sonar", "metadata", "webServerAddress");
    }

    Dictionary<string, Channel> Read()
    {
        object all = Get(server + "/volumeSettings/classic");
        var r = new Dictionary<string, Channel>(); r["masters"] = Parse(In(all, "masters"));
        foreach (var d in (Dictionary<string, object>)In(all, "devices")) r[d.Key] = Parse(d.Value);
        return r;
    }

    static Channel Parse(object o)
    {
        return new Channel { Volume = Convert.ToDouble(In(o, "classic", "volume"), CultureInfo.InvariantCulture), Muted = (bool)In(o, "classic", "muted") };
    }

    static object In(object o, params string[] path) { foreach (string p in path) o = ((Dictionary<string, object>)o)[p]; return o; }

    void Put(string channel, string what, string value)
    {
        Send(server + "/volumeSettings/classic/" + (channel == "masters" ? "Master" : channel) + "/" + what + "/" + value, "PUT");
    }

    void PutVolume(string channel, double v) { Put(channel, "Volume", v.ToString("0.00##", CultureInfo.InvariantCulture)); }

    static object Get(string url) { return new JavaScriptSerializer().DeserializeObject(Send(url, "GET")); }

    static string Send(string url, string method)
    {
        var u = new Uri(url);
        if (!u.IsLoopback) throw new IOException("hlásí cizí adresu"); // the certificate check below is safe only on this computer
        var q = (HttpWebRequest)WebRequest.Create(u);
        q.Method = method; q.Proxy = null; q.Timeout = 2000; q.ContentLength = 0;
        q.ServerCertificateValidationCallback = delegate { return true; };
        using (var a = q.GetResponse()) using (var s = new StreamReader(a.GetResponseStream())) return s.ReadToEnd();
    }
}
