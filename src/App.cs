using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyTitle("KEYMIGO")]
[assembly: AssemblyProduct("KEYMIGO")]
[assembly: AssemblyCompany("Jakub Linart")]
[assembly: AssemblyVersion("2.1.0")] // raise this, build, and every installed KEYMIGO offers the update

public class Deck
{
    class Item { public string Title, Sub = "", Icon, Type, Target = "", Name = "", Hint = ""; public int Color = -1, Pressed = -1; public AppEntry Game; }
    class Group { public string Title, Icon; public AppEntry App; public bool Play; public List<Item> Items; }

    static readonly string Red = Palette.Hex(Palette.Red), White = Palette.Hex(Palette.White); // the volume is always white, whatever the profile
    const string Quiet = "#A3ACBD";
    static readonly string[][] Channels = { new[]{"masters","MASTER"}, new[]{"game","Hra"}, new[]{"chatRender","Discord"}, new[]{"media","Hudba"}, new[]{"aux","Aux"} };

    readonly Window w; readonly Application app; readonly string file;
    readonly Pad pad; readonly Sonar sonar = new Sonar();
    readonly Forms.NotifyIcon tray = new Forms.NotifyIcon();
    readonly DispatcherTimer saver = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
    readonly Bubble sheet = new Bubble(T("KEYMIGO: tahák"), true), bubble = new Bubble("KEYMIGO: bublina"); string about = ""; DateTime until; // what the bubble is about and when it goes away
    DateTime turning; bool once; // see Turn
    readonly Button[] keys = new Button[9], crosses = new Button[9]; // numbered like Profile.Keys
    static readonly TimeSpan NapAfter = TimeSpan.FromMinutes(10); bool asleep;
    readonly List<AppEntry> installed; List<AppEntry> games = Games.Installed(); Settings s;
    int sel; string open = "", channel = "masters"; bool filling, drawing, quitting, toldAboutTray, pick, game; Point? dragFrom; ContextMenu menu;
    class Step { public string Json; public int Key; }
    readonly DispatcherTimer mixing = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) }; Action<int> mixed; // spares the pad while a slider moves
    Btn shown; bool shownOn; // key whose colour is just being mixed, and which of its two colours
    readonly HashSet<Btn> lit = new HashSet<Btn>(); // keys pressed into their other colour
    readonly Stack<Step> past = new Stack<Step>(); string last;

    static readonly string SoundFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "zvuky"); // next to the program
    readonly Obs obs = new Obs(Obs.Settings); string scenes = ""; readonly Sounds sounds = new Sounds();
    Discord discord; bool unread; int glow; DateTime wave; readonly DispatcherTimer pulse = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(50) }; // a direct message waits; see Pulse

    static string T(string cs) { return Lang.T(cs); }
    T F<T>(string name) where T : class { return (T)w.FindName(name); }

    public Deck(Application a, string settingsFile)
    {
        app = a; file = settingsFile;
        w = (Window)Lang.Page("Window.xaml");
        installed = Installed();
        s = Settings.Load(file) ?? FirstRun(installed); s.Offer(installed); s.OfferSounds(); s.Fix(); s.English = Lang.English; string trouble = null; try { Sounds.Unpack(SoundFolder); string old = Path.Combine(Path.GetDirectoryName(file), "zvuky"); if (!old.Equals(SoundFolder, StringComparison.OrdinalIgnoreCase)) Sounds.Remove(old); } catch (Exception e) { trouble = e.Message; }
        s.FindSounds(SoundFolder); last = Content();
        pad = new Pad(Path.Combine(Path.GetDirectoryName(file), "klavesnicka-puvodni.json"));
        BuildOnce();
        pad.Changed += () => w.Dispatcher.BeginInvoke(new Action(Links));
        sonar.Changed += () => w.Dispatcher.BeginInvoke(new Action(() => { Links(); Draw(); Tell(); }));
        obs.Changed += () => w.Dispatcher.BeginInvoke(new Action(() => { Links(); Draw(); var now = obs.State; string list = now == null ? "" : string.Join("\n", now.Scenes); if (list != scenes) { scenes = list; Library(); } }));
        obs.Failed += why => w.Dispatcher.BeginInvoke(new Action(() => Trouble("OBS", why)));
        sounds.Changed += () => w.Dispatcher.BeginInvoke(new Action(Draw)); sounds.Failed += why => w.Dispatcher.BeginInvoke(new Action(() => Trouble(T("Zvuk"), why)));
        Tray(); Hotkeys(); Library(); Select(0); Draw(); Links(); Newer(false);
        if (trouble != null) Say(T("Zvuky se nepodařilo připravit: ") + trouble, true);
        if (s.Rescued != null) { Say(T("Nastavení se nedalo přečíst, vrátil jsem zálohu z ") + s.Rescued + ".", true); SaveNow(); }
        if (Settings.Backups(file).Count == 0) Backup(); Save();
        var watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; watch.Tick += delegate { if (Asleep() != asleep) Draw(); }; watch.Start(); pulse.Tick += delegate { Pulse(); };
        pad.Start(); sonar.Start(); obs.Start(); Listen();
    }

    public void Open() { Newer(false); Look(false); games = Games.Installed(); w.Show(); if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal; w.Activate(); }

    // ---- data ----
    static Settings FirstRun(List<AppEntry> installed)
    {
        var s = new Settings();
        s.Offer(installed);
        Func<string, int, Btn> run = (n, c) => { var f = s.Apps.FirstOrDefault(i => i.Name == n); return f == null ? new Btn() : new Btn { Type = "run", Target = f.Target, Name = f.Name, Color = c }; };
        var main = new Profile { Name = "Hlavní", Color = Palette.White };
        var second = new Profile { Name = "DaVinci", Color = Palette.Blue };
        main.Keys = new List<Btn> { new Btn { Type = "mic", Color = 0 }, new Btn { Type = "dir", Target = Downloads(), Name = "Stažené soubory" }, run("Firefox", 3), run("Discord", 2), new Btn(), new Btn { Type = "prof", Target = second.Id, Color = Palette.Blue } };
        second.Keys = Enumerable.Range(0, 5).Select(_ => new Btn()).Concat(new[] { new Btn { Type = "prof", Target = main.Id, Color = Palette.White } }).ToList();
        s.Profiles.Add(main); s.Profiles.Add(second); s.Active = main.Id;
        return s;
    }

    static dynamic Shell() { return Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); }
    static string Downloads() { return (string)Shell().NameSpace("shell:Downloads").Self.Path; }

    // everything the Start menu knows, Store apps included
    static List<AppEntry> Installed()
    {
        var all = new List<AppEntry>();
        foreach (dynamic i in Shell().NameSpace("shell:AppsFolder").Items())
        {
            string name = i.Name, id = i.Path;
            if (name.StartsWith("Uninstall", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Odinstal", StringComparison.OrdinalIgnoreCase) || id.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;
            all.Add(new AppEntry { Name = name, Target = @"shell:AppsFolder\" + id });
        }
        return all.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    void Save() { saver.Stop(); saver.Start(); }
    // switching profiles is not a change to take back, and neither is the connection to Discord
    string Content() { string a = s.Active, d = s.DiscordApp; bool on = s.Direct, en = s.English; s.Active = s.DiscordApp = ""; s.Direct = s.English = false; try { return s.Json(); } finally { s.Active = a; s.DiscordApp = d; s.Direct = on; s.English = en; } }
    void Undo()
    {
        SaveNow(); if (past.Count == 0) return;
        var x = past.Pop(); Take(Settings.Parse(x.Json), x.Key); last = Content(); SaveNow(); Backup(); Say(T("Poslední změna je vrácená."));
    }
    // puts other settings in place of the present ones; the next save makes it one step to take back
    void Take(Settings back, int key)
    {
        var js = new System.Web.Script.Serialization.JavaScriptSerializer();
        var now = s.Profiles.Select(js.Serialize).ToList(); var changed = back.Profiles.FirstOrDefault(p => !now.Contains(js.Serialize(p))); // show the profile where something comes back
        back.Active = changed != null ? changed.Id : s.Active; back.Direct = s.Direct; back.DiscordApp = s.DiscordApp; back.English = s.English; s = back; s.Active = s.Current.Id; lit.Clear();
        Brand(); Library(); Select(key);
    }

    void Backup() { try { s.Backup(file, DateTime.Today); } catch (Exception e) { Say(T("Záloha se neuložila: ") + e.Message, true); } }
    void Restore(string from, string done)
    {
        try { SaveNow(); var back = Settings.Parse(File.ReadAllText(from)); back.FindSounds(SoundFolder); Take(back, 0); SaveNow(); Say(done); } catch (Exception) { Say(T("Tohle není záloha KEYMIGO: ") + from, true); }
    }
    void BackupMenu()
    {
        SaveNow(); var m = menu = new ContextMenu { Style = (Style)w.FindResource("Menu"), PlacementTarget = F<Button>("Backup"), Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var x in Settings.Backups(file))
        {
            var b = x; string day = Settings.Day(b.Key); try { var o = Settings.Parse(File.ReadAllText(b.Value)); o.Active = o.DiscordApp = ""; o.Direct = o.English = false; if (o.Json() == last) continue; } catch (Exception) { continue; } // same as now, or unreadable
            Entry(m, "\uE81C", T("Vrátit, jak to bylo ") + day, () => Restore(b.Value, T("Tlačítka a barvy jsou jako ") + day + T(". Zpátky je dáš přes Vrátit změnu.")));
        }
        if (m.Items.Count == 0) { Entry(m, "\uE73E", T("Poslední stav je zálohovaný, starší tu zatím není"), () => { }); ((MenuItem)m.Items[0]).IsEnabled = false; }
        Entry(m, "\uE74E", T("Uložit zálohu do souboru"), () => {
            var d = new Microsoft.Win32.SaveFileDialog { Title = T("Kam uložit zálohu"), FileName = T("KEYMIGO záloha ") + DateTime.Today.ToString("yyyy-MM-dd") + ".json", Filter = T("Záloha KEYMIGO|*.json") }; if (d.ShowDialog(w) != true) return;
            try { s.Save(d.FileName); Say(T("Záloha je uložená: ") + d.FileName); } catch (Exception e) { Say(T("Záloha se neuložila: ") + e.Message, true); } });
        Entry(m, "\uE8E5", T("Načíst zálohu ze souboru"), () => {
            var d = new Microsoft.Win32.OpenFileDialog { Title = T("Vyber zálohu"), Filter = T("Záloha KEYMIGO|*.json") }; if (d.ShowDialog(w) == true) Restore(d.FileName, T("Záloha je načtená. Zpátky to dáš přes Vrátit změnu.")); });
        m.IsOpen = true;
    }
    void SaveNow()
    {
        saver.Stop(); string now = Content(); bool changed = now != last;
        if (changed) { past.Push(new Step { Json = last, Key = sel }); last = now; }
        F<Button>("Undo").IsEnabled = past.Count > 0;
        try { s.Save(file); } catch (Exception e) { Say(T("Nastavení se neuložilo: ") + e.Message, true); return; }
        if (changed) Backup();
    }

    string ProfileName(string id) { var p = s.Profiles.FirstOrDefault(x => x.Id == id); return p == null ? null : NameOf(p); }
    static string Place(int i) { return i < 6 ? T("Tlačítko ") + (i + 1) : i == Profile.Up ? T("Kolečko doprava") : i == Profile.Down ? T("Kolečko doleva") : T("Zmáčknutí kolečka"); }
    static string NameOf(Profile p) { return p.Name.Trim() == "" ? T("Bez názvu") : T(p.Name.Trim()); }

    string NameOf(Btn k)
    {
        if (k.Type == "none") return T("Prázdné");
        if (k.Name.Trim() != "") return T(k.Name.Trim()); // ready-made names are stored in Czech
        string t = k.Target.Trim();
        switch (k.Type)
        {
            case "mic": return T("Mikrofon");
            case "mute": return T("Ztlumit: ") + ChannelName(t);
            case "sheet": return T("Tahák");
            case "rec": return T("Nahrávat");
            case "pre": case "cam": { var now = obs.State; return (now == null ? null : now.Camera(t)) ?? T("Kamera ") + t; }
                case "vol": return t == "mute" ? T("Ztlumit") : t == "up" ? T("Hlasitost +") : T("Hlasitost −");
            case "snd": return t == "" ? T("Přehrát zvuk") : Path.GetFileNameWithoutExtension(t);
            case "prof": return T("Na ") + (ProfileName(t) ?? T("smazaný profil"));
            case "dir": { string n = Path.GetFileName(t.TrimEnd('\\', '/')); return n == "" ? T("Otevřít složku") : n; }
            case "web": return t == "" ? T("Otevřít web") : t.Replace("https://", "").Replace("http://", "").Replace("www.", "").TrimEnd('/');
            case "keys": return t == "" ? T("Vlastní zkratka") : Lang.Keys(t);
            default: return t;
        }
    }

    List<Group> Groups()
    {
        var other = s.Profiles.FirstOrDefault(p => p != s.Current) ?? s.Current;
        var g = new List<Group> {
            new Group { Title = T("Systém"), Icon = "\uE7F4", Items = new List<Item> {
                new Item { Title = T("Otevřít složku"), Icon = "\uE8B7", Type = "dir" }, new Item { Title = T("Otevřít web"), Icon = "\uE774", Type = "web" },
                new Item { Title = T("Vlastní zkratka"), Icon = "\uE765", Type = "keys" }, new Item { Title = T("Přepnout profil"), Icon = "\uE8AB", Type = "prof", Target = other.Id },
                new Item { Title = T("Tahák"), Sub = T("Ukáže, co které tlačítko dělá"), Icon = "\uE897", Type = "sheet" },
                Key("Výstřižek", "\uE8C6", "Win + Shift + S"), Key("Ukázat plochu", "\uE7F4", "Win + D"), Key("Zamknout počítač", "\uE72E", "Win + L") } },
            new Group { Title = T("Zvuk a Sonar"), Icon = "\uE767", Items = new List<Item> {
                new Item { Title = T("Mikrofon"), Sub = T("Vypnutý svítí červeně"), Icon = "\uE720", Type = "mic" },
                Key("Hudba: přehrát / pauza", "\uE768", "MediaPlayPause"), Key("Hudba: další skladba", "\uE893", "MediaNextTrack"),
                Knob("Kolečko: hra", "\uE7FC", "game"), Knob("Kolečko: Discord", "\uE8BD", "chatRender"), Knob("Kolečko: hudba", "\uE8D6", "media"),
                Mute("Ztlumit: hra", "Game", "game"), Mute("Ztlumit: Discord", "Chat", "chatRender"), Mute("Ztlumit: hudba", "Media", "media"), Mute("Ztlumit: aux", "Aux", "aux") } } };
        g.Add(new Group { Title = T("Zvuky"), Icon = "\uE8D6", Items = Sounds.Ours.Select(o => new Item { Title = T(o[1]), Name = o[1], Icon = "\uE8D6", Type = "snd", Target = Path.Combine(SoundFolder, o[0] + ".mp3") }).Concat(new[] { new Item { Title = T("Vlastní zvuk"), Sub = T("Vybereš ho ze souboru"), Icon = "\uE8B7", Type = "snd" } }).ToList() });
        g.Add(new Group { Title = T("Hry"), Icon = "\uE7FC", Play = true, Items = Known.Shops(installed).Select(Launch).Concat(s.Games.Select(x => { var i = Launch(x); i.Title = x.Name; i.Game = x; return i; })).ToList() });
        foreach (var a in s.Apps)
        {
            var items = new List<Item> { Launch(a) };
            items.AddRange(Known.For(a.Name).Select(c => Key(c[0], "\uE765", c[1])));
            if (a.Name.StartsWith("OBS Studio"))
            {
                items.Add(new Item { Title = T("Nahrávat: začít a skončit"), Sub = T("Červená svítí, když se opravdu nahrává"), Icon = "\uE7C8", Type = "rec", Pressed = Palette.Red, Hint = obs.Allowed ? "" : T(AllowObs) });
                Func<string, string, string, int, IEnumerable<Item>> row = (type, title, sub, lit) => Enumerable.Range(1, 3).Select(n => new Item { Title = title + n, Sub = sub, Icon = "\uE714", Type = type, Target = n.ToString(), Color = Palette.Off, Pressed = lit, Hint = obs.Allowed ? "" : T(AllowObs) });
                items.AddRange(row("pre", T("Předstřih: kamera "), T("Zelená svítí v předstřihu"), 0).Concat(row("cam", T("Střih: kamera "), T("Červená svítí ve vysílání"), Palette.Red)));
                var now = obs.State; if (now != null) items.AddRange(now.Scenes.Select(n => new Item { Title = T("Scéna: ") + n, Icon = "\uE8A9", Type = "scene", Target = n }));
            }
            items.Add(new Item { Title = T("Nový příkaz"), Sub = T("Vlastní zkratka pro tenhle program"), Icon = "\uE710", Type = "keys" });
            g.Add(new Group { Title = a.Name, Icon = Letter(a.Name), App = a, Items = items });
        }
        return g;
    }
    static Item Launch(AppEntry a) { return new Item { Title = T("Spustit ") + a.Name, Icon = Letter(a.Name), Type = "run", Target = a.Target, Name = a.Name }; }
    static Item Key(string title, string icon, string combo) { return new Item { Title = T(title), Name = title, Sub = combo.StartsWith("Media") ? "" : Lang.Keys(combo), Icon = icon, Type = "keys", Target = combo }; }
    static Item Knob(string title, string icon, string ch) { return new Item { Title = T(title), Name = title, Icon = icon, Type = "knob", Target = ch }; }
    static Item Mute(string title, string inSonar, string ch) { return new Item { Title = T(title), Name = title, Sub = T("Kanál ") + inSonar + T(", ztlumený svítí červeně"), Icon = "\uE74F", Type = "mute", Target = ch }; }
    static string Letter(string n) { return n.Trim().Substring(0, 1).ToUpper(); }

    // ---- what the keys do ----
    // While this window is in front, the first press picks the key for editing and the second one runs it. Muting and cameras never wait.
    void FromPad(int i)
    {
        bool live = s.Current.Keys[i].Mutes() != null || Camera(s.Current.Keys[i]), picked = i == sel;
        if (menu != null) menu.IsOpen = false;
        if (w.IsActive && !picked) Select(i);
        if (w.IsActive && Key().Type == "none") Menu(i);
        else if (w.IsActive && !picked && !live) Say(T("Upravuješ tlačítko ") + (i + 1) + T(". Zmáčkni ho znovu a spustí se."));
        else Press(i, w.IsActive);
    }

    void Press(int i, bool fromWindow)
    {
        Btn k = s.Current.Keys[i]; string t = k.Target.Trim(); bool read = sheet.Visible; if (k.Type != "vol") sheet.Hide(); // whoever presses a key has found it
        if (i < 6 && k.Pressed >= 0 && Lightable(k) && !Tracked(k))
        {
            if (k.Blink) { lit.Add(k); var off = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) }; off.Tick += delegate { off.Stop(); lit.Remove(k); Draw(); }; off.Start(); }
            else if (!lit.Remove(k)) lit.Add(k);
            Draw();
        }
        try
        {
            switch (k.Type)
            {
                case "none": Say(Place(i) + T(" je prázdné. Vyber mu něco ze seznamu vpravo.")); break;
                case "sheet": if (!read) Cheat(6); break;
                case "mic": case "mute": Announce(k.Mutes()); sonar.ToggleMute(k.Mutes()); if (sonar.State == null) Say((k.Type == "mic" ? T("Mikrofon") : T("Zvuk")) + T(" nejde přepnout, Sonar ") + T(sonar.Status) + ".", true); break;
                case "knob": channel = channel == t ? "masters" : t; Say(T("Kolečko teď ovládá: ") + ChannelName() + "."); Draw(); Announce(channel); Tell(); break;
                case "vol": Announce(channel); if (t == "mute") sonar.ToggleMute(channel); else sonar.Turn(channel, t == "up" ? 1 : -1); break;
                case "prof": if (ProfileName(t) == null) Say(T("Tenhle profil už neexistuje. Vyber jiný dole."), true); else Go(t); break;
                case "keys":
                    if (Combo.Parse(t) == null) Say(T("Tlačítku chybí zkratka. Nastav ji dole."), true);
                    else if (fromWindow && !t.StartsWith("Media")) Say(T("Zkratka ") + Lang.Keys(t) + T(" jde do programu, který je zrovna vpředu. Vyzkoušej ji přímo tlačítkem na klávesnici."));
                    else Combo.Send(t, i == Profile.Up || i == Profile.Down ? 0 : 50); break; // turning sends many, waiting would make it lag
                case "snd": if (File.Exists(t)) sounds.Play(t); else Say(t == "" ? T("Tlačítku chybí zvuk. Vyber ho dole.") : T("Zvuk neexistuje: ") + t, true); break;
                case "rec": case "scene": case "pre": case "cam":
                    if (obs.State == null) Trouble(obs.Status == Obs.Off ? T("OBS neběží") : "OBS", obs.Status == Obs.Off ? T("Zapni OBS a zmáčkni to znovu.") : obs.Status == Obs.Closed ? T(AllowObs) : T("KEYMIGO se k OBS nemůže připojit."));
                    else if (k.Type == "rec") obs.Record(); else if (k.Type == "scene") obs.Show(t); else { var on = obs.State; string at = on == null ? null : on.Camera(t); if (at == null) Trouble(T("Kamera ") + t, T("V OBS na ni chybí scéna.")); else if (k.Type == "cam") obs.Cut(at); else obs.Prepare(at); } break;
                case "dir": if (!Directory.Exists(t)) Say(t == "" ? T("Tlačítku chybí složka. Vyber ji dole.") : T("Složka neexistuje: ") + t, true); else Run(t); break;
                case "web": Uri u; if (!Uri.TryCreate(t.Contains("://") ? t : "https://" + t, UriKind.Absolute, out u) || (u.Scheme != "http" && u.Scheme != "https")) Say(T("Adresa webu není správně: ") + t, true); else Run(u.AbsoluteUri); break;
                case "run": if (t.StartsWith(@"shell:AppsFolder\")) Process.Start("explorer.exe", "\"" + t + "\""); else Run(t); Say(T("Spouštím ") + NameOf(k) + "."); break;
            }
        }
        catch (Exception e) { Say(NameOf(k) + T(": nejde spustit (") + e.Message + ")", true); }
    }
    static bool Lightable(Btn k) { return k.Type != "none" && k.Type != "prof"; }
    const string AllowObs = "Jednou v OBS zapni: Nástroje, Nastavení WebSocket serveru, Povolit WebSocketový server.";
    // over a game the window is hidden, so the bubble tells it too
    void Trouble(string title, string why) { Say(why); if (!w.IsActive) bubble.Show("\uE783", title, "", -1, Red, TimeSpan.FromSeconds(1.8)); }
    static bool Camera(Btn k) { return k.Type == "pre" || k.Type == "cam"; }
    static bool Tracked(Btn k) { return Camera(k) || new[] { "mic", "mute", "knob", "snd", "rec", "scene" }.Contains(k.Type); } // their real state is known, so nothing is guessed from presses
    bool? IsOn(Btn k)
    {
        if (k == shown) return shownOn;
        if (k.Type == "knob") return channel == k.Target;
        if (k.Type == "snd") return k.Target != "" && sounds.Playing == k.Target.Trim();
        var now = obs.State; if (Camera(k)) return now == null ? (bool?)null : now.Lit(k);
        if (k.Type == "rec" || k.Type == "scene") return now != null ? k.Type == "rec" ? now.Recording : now.Scene == k.Target.Trim() : obs.Status == Obs.Off ? false : (bool?)null;
        return k.Mutes() == null ? lit.Contains(k) : Muted(k);
    }

    // ---- direct messages in Discord ----
    const string AskDiscord = "Kdyby se Discord zeptal, jestli to KEYMIGO smí vědět, potvrď to v jeho okně.";
    void Listen()
    {
        if (discord != null) discord.Stop(); discord = null; unread = false; if (!s.Direct || s.DiscordApp == "") return;
        var d = discord = new Discord(s.DiscordApp, Path.Combine(Path.GetDirectoryName(file), "discord.klic"));
        d.Changed += () => w.Dispatcher.BeginInvoke(new Action(Links)); d.Came += type => w.Dispatcher.BeginInvoke(new Action(() => { if (d == discord && type == Discord.Person) Message(); })); d.Start();
    }
    // ten seconds of slow breathing in the key's own colour, half a minute of red, and the same again until Discord is in front.
    // Few steps on purpose, and none with nobody at the computer: the pad seems to save every colour for good (a write takes it
    // 7 ms each time, a question 2), and nobody knows how many it bears. This is 25 writes a round, a smooth one would be 80.
    void Message() { if (unread || Front("Discord")) return; unread = true; glow = 0; wave = DateTime.UtcNow; Draw(); pulse.Start(); }
    void Pulse()
    {
        if (!unread || Front("Discord")) { unread = false; pulse.Stop(); Draw(); return; }
        if (DateTime.UtcNow > wave.AddSeconds(40) && !Away()) wave = DateTime.UtcNow;
        int was = glow; glow = Glow((DateTime.UtcNow - wave).TotalSeconds); if (glow == was) return;
        if (glow < 0 || was < 0) Draw(); else Lights(); // the window does not breathe
    }
    // brightness in percent: four breaths, each with a whole second of full light; -1 = red
    public static int Glow(double seconds)
    {
        double t = seconds % 2.5; t = Math.Min(t, 2.6 - t); return seconds >= 10 ? -1 : t < 0.3 ? 0 : t < 0.55 ? 40 : t < 0.8 ? 70 : 100;
    }
    int Tint(Btn k)
    {
        int own = s.Current.Shade(k, IsOn(k)); if (!unread || !Discord.Is(k)) return own;
        return glow < 0 ? Palette.Red : Palette.Light(own) == 0 ? Palette.Purple : own; // a dark key has nothing to breathe with
    }
    void Lights()
    {
        var p = s.Current; pad.Show(p.Effect > 0 && !asleep ? new[] { p.Effect, (s.Bright + 24) / 25, p.Speed }
            : p.Keys.Take(6).Select(k => asleep ? 0 : Palette.Dim(Palette.Light(Tint(k)), unread && glow >= 0 && Discord.Is(k) ? s.Bright * glow / 100 : s.Bright)).ToArray());
    }
    static IntPtr front; static string owner; // finding the program of a window is slow, so only when the window changes
    static bool Front(string program)
    {
        var h = GetForegroundWindow(); if (h != front) { int id; GetWindowThreadProcessId(h, out id); front = h; try { owner = Process.GetProcessById(id).ProcessName; } catch (Exception) { owner = ""; front = IntPtr.Zero; } }
        return program.Equals(owner, StringComparison.OrdinalIgnoreCase);
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int id);

    static void Run(string what) { Process.Start(new ProcessStartInfo(what) { UseShellExecute = true, WorkingDirectory = File.Exists(what) ? Path.GetDirectoryName(what) : "" }); }

    // volume and shortcuts go with every step; opening a program or switching a profile happens once, until the knob rests for a moment
    void Turn(int d)
    {
        if (!once || DateTime.UtcNow > turning)
        {
            int i = d > 0 != s.KnobReversed ? Profile.Up : Profile.Down; var k = s.Current.Keys[i];
            once = k.Type != "vol" && (k.Type != "keys" || Combo.Parse(k.Target) == null); Press(i, w.IsActive);
        }
        turning = DateTime.UtcNow.AddMilliseconds(400);
    }

    // the bubble waits for Sonar's answer, so it never shows the old volume
    void Announce(string what) { about = what; until = DateTime.UtcNow.AddSeconds(1.8); }
    void Tell()
    {
        var left = until - DateTime.UtcNow; if (left <= TimeSpan.Zero) return;
        var c = Heard(about); bool mic = about == "chatCapture"; string title = mic ? T("Mikrofon") : ChannelName(about);
        if (c == null) bubble.Show("\uE783", T("Sonar neběží"), "", -1, Red, left);
        else if (mic) bubble.Show(c.Muted ? "\uEC54" : "\uE720", title, c.Muted ? T("vypnutý") : T("zapnutý"), -1, c.Muted ? Red : Palette.Hex(0), left);
        else bubble.Show(c.Muted ? "\uE74F" : "\uE767", title, c.Muted ? T("ztlumeno") : Math.Round(c.Volume * 100) + " %", c.Volume, c.Muted ? Red : White, left);
    }
    static readonly int[] Wheel = { Profile.Down, Profile.Push, Profile.Up }; // as they stand in the window, from the left
    static string WheelName(Profile p) { return p.Turns(true) ? T("Snímky") : T("Vlastní"); }
    string ChannelName() { return ChannelName(channel); }
    static string ChannelName(string ch) { return Channels.Where(c => c[0] == ch).Select(c => T(c[1])).FirstOrDefault() ?? ch; }
    void Go(string id) { s.Active = id; Save(); Select(sel); Library(); Say(T("Profil ") + NameOf(s.Current) + "."); if (!w.IsActive) Cheat(3); }

    // the caps have no labels, so this shows the pad as it lies on the desk and what each key does
    void Cheat(double seconds) { sheet.Fill(Sheet()); sheet.Show(720, 312, TimeSpan.FromSeconds(seconds)); }
    FrameworkElement Sheet()
    {
        var p = s.Current; var all = new DockPanel();
        var title = new TextBlock { Text = NameOf(p), FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(6, 2, 0, 6) }; DockPanel.SetDock(title, Dock.Top); all.Children.Add(title);
        var c = !p.ByVolume() || sonar.State == null ? null : sonar.State[channel];
        var knob = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        knob.Children.Add(new TextBlock { Text = p.ByVolume() ? ChannelName() : WheelName(p), FontSize = 14, TextAlignment = TextAlignment.Center });
        if (p.ByVolume()) knob.Children.Add(new TextBlock { Text = c == null ? "?" : c.Muted ? T("Ticho") : Math.Round(c.Volume * 100) + " %", FontSize = 20, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center });
        var round = new Border { Width = 124, Height = 124, CornerRadius = new CornerRadius(62), Margin = new Thickness(0, 0, 0, 6), Background = Paint("#1A1F28"), BorderBrush = Paint(c != null && c.Muted ? Red : White), BorderThickness = new Thickness(6), Child = knob };
        var side = new StackPanel { Width = 156, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; side.Children.Add(round);
        if (!p.Turns(false)) foreach (int i in Wheel) side.Children.Add(new TextBlock { Text = (i == Profile.Up ? T("Doprava: ") : i == Profile.Down ? T("Doleva: ") : T("Stisk: ")) + NameOf(p.Keys[i]), FontSize = 13, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        DockPanel.SetDock(side, Dock.Right); all.Children.Add(side);
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Rows = 2 }; TextElement.SetFontSize(grid, 15); all.Children.Add(grid);
        for (int i = 0; i < 6; i++)
        {
            string color = Palette.Hex(Tint(p.Keys[i]));
            grid.Children.Add(new Border { Margin = new Thickness(6), Padding = new Thickness(11, 10, 11, 8), CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1.5, 1.5, 1.5, 5), BorderBrush = Paint(color), Background = Paint(color, 0.22), Opacity = p.Keys[i].Type == "none" ? 0.5 : 1, Child = Face(i) });
        }
        return all;
    }

    // the pad sends F13-F21, see Pad.Map
    void Hotkeys()
    {
        IntPtr h = new WindowInteropHelper(w).EnsureHandle(); int dark = 1; DwmSetWindowAttribute(h, 20, ref dark, 4);
        HwndSource.FromHwnd(h).AddHook((IntPtr hwnd, int msg, IntPtr id, IntPtr l, ref bool done) => {
            if (msg != 0x0312) return IntPtr.Zero;
            int n = id.ToInt32() & 15; done = true;
            if (n < 6) FromPad(n); else if (n == 8) Press(Profile.Push, w.IsActive); else Turn(n == 6 ? 1 : -1);
            return IntPtr.Zero;
        });
        // Windows drops a key that comes while Shift, Ctrl or Alt is held, unless it is registered with them too; in a game they are held all the time
        Func<int, int, bool> ours = (i, held) => RegisterHotKey(h, i + 16 * held, (i < 6 || i == 8 ? 0x4000u : 0u) | (uint)held, 0x7Cu + (uint)i);
        var taken = Enumerable.Range(0, 9).Where(i => !ours(i, 0)).Select(i => "F" + (13 + i)).ToList(); for (int i = 0; i < 9; i++) for (int held = 1; held < 8; held++) ours(i, held);
        if (taken.Count > 0) Say(T("Klávesy ") + string.Join(", ", taken) + T(" už používá jiný program, část tlačítek nebude fungovat."), true);
        else Say(T("Klikni na prázdné tlačítko, nebo na některé přetáhni program či složku z plochy."));
    }

    // ---- window ----
    void BuildOnce()
    {
        foreach (int n in Enumerable.Range(0, 6).Concat(Wheel))
        {
            int i = n; var b = keys[i] = new Button { Style = (Style)w.FindResource("Deck") };
            b.Click += delegate { Select(i); if (Key().Type == "none") Menu(i); };
            b.ContextMenu = new ContextMenu(); b.ContextMenuOpening += (o, e) => { e.Handled = true; Menu(i); };
            b.MouseDoubleClick += delegate { Press(i, true); };
            Draggable(b, () => i);
            b.DragOver += (o, e) => { e.Effects = Effect(e); if (e.Effects != DragDropEffects.None) b.Tag = Brushes.White; e.Handled = true; };
            b.DragLeave += delegate { Draw(); };
            b.Drop += (o, e) => {
                e.Effects = Effect(e); e.Handled = true;
                var item = e.Data.GetData(typeof(Item)) as Item;
                if (item != null) { sel = i; Put(item); }
                else if (e.Data.GetDataPresent(typeof(int))) { int from = (int)e.Data.GetData(typeof(int)); var k = s.Current.Keys; var x = k[i]; k[i] = k[from]; k[from] = x; Save(); Select(i); Say(T("Příkazy jsou prohozené.")); }
                else
                {
                    Btn k = null; try { k = Drop.Read(e.Data); } catch (Exception x) { Say(T("Tohle na tlačítko nejde: ") + x.Message, true); }
                    if (k != null) { sel = i; Put(new Item { Type = k.Type, Target = k.Target, Name = k.Name }); }
                }
            };
            var cross = crosses[i] = new Button { Style = (Style)w.FindResource("Cross"), ToolTip = T("Vymazat") }; cross.Click += delegate { sel = i; Clear(); keys[i].Focus(); };
            var cell = new Grid(); cell.Children.Add(b); cell.Children.Add(cross); F<System.Windows.Controls.Primitives.UniformGrid>(i < 6 ? "Keys" : "KnobKeys").Children.Add(cell);
            if (i > 5) { b.Height = 60; cross.VerticalAlignment = VerticalAlignment.Center; cross.Margin = new Thickness(0, 0, 13, 0); }
        }
        var auto = new RadioButton { Style = (Style)w.FindResource("Pill"), GroupName = "kc", Content = T("Podle profilu"), Tag = -1 };
        Chosen(auto, () => { Key().Color = -1; Changed(); }); F<StackPanel>("KeyColors").Children.Add(auto);
        var same = new RadioButton { Style = (Style)w.FindResource("Pill"), GroupName = "ac", Content = T("Beze změny"), Tag = -1 };
        Chosen(same, () => { Lit(-1); Changed(); }); F<StackPanel>("PressedColors").Children.Add(same);
        Ticked("Blink", on => { Key().Blink = on; Lit(Key().Pressed); Changed(); });
        for (int n = 0; n < Palette.Names.Length; n++)
        {
            int c = n;
            if (c != Palette.Red) F<StackPanel>("KeyColors").Children.Add(Swatch("kc", c, () => Key().Color = c));
            F<StackPanel>("PressedColors").Children.Add(Swatch("ac", c, () => Lit(c)));
            if (c != Palette.Off && c != Palette.Red) F<StackPanel>("ProfileColors").Children.Add(Swatch("pc", c, () => s.Current.Color = c));
        }
        F<StackPanel>("KeyColors").Children.Add(OwnColor("kc", () => { var k = Key(); shown = k; shownOn = false; mixed = c => k.Color = c; return k.Color; }));
        F<StackPanel>("PressedColors").Children.Add(OwnColor("ac", () => { var k = Key(); lit.Remove(k); shown = k; shownOn = true; mixed = c => k.Pressed = c; return k.Pressed; }));
        F<StackPanel>("ProfileColors").Children.Add(OwnColor("pc", () => { var p = s.Current; mixed = c => p.Color = c; return p.Color; }));
        foreach (string n in Tones)
        {
            var t = F<Slider>(n); t.ValueChanged += delegate { if (filling) return; Shades(); mixing.Start(); };
            Draggable(t);
        }
        foreach (var x in Pad.Effects)
        {
            var e = x; var b = new RadioButton { Style = (Style)w.FindResource("Pill"), GroupName = "fx", Content = T(e.Value), Tag = e.Key, Margin = new Thickness(0, 0, 8, 8) };
            Chosen(b, () => { s.Current.Effect = e.Key; Save(); Select(sel); Say(e.Key == 0 ? T("V tomhle profilu svítí barvy tlačítek.") : T(e.Value) + T(". Barvy tlačítek teď v tomhle profilu neuvidíš, ani červený mikrofon.")); }); F<WrapPanel>("EffectList").Children.Add(b);
        }
        On("Effect", () => { var p = F<System.Windows.Controls.Primitives.Popup>("EffectPick"); p.PlacementTarget = F<Button>("Effect"); p.IsOpen = true; Say(T("Klikej a koukej na klávesnici, světla se mění rovnou.")); });
        F<Slider>("EffectSpeed").ValueChanged += (o, e) => { if (drawing) return; s.Current.Speed = (int)e.NewValue; Changed(); }; Draggable(F<Slider>("EffectSpeed"));
        mixing.Tick += delegate { Mix(); Draw(); };
        var picker = F<System.Windows.Controls.Primitives.Popup>("Picker");
        picker.Closed += delegate { if (mixing.IsEnabled) Mix(); shown = null; Changed(); };
        picker.Child.KeyDown += (o, e) => { if (e.Key == System.Windows.Input.Key.Escape || e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; picker.IsOpen = false; ((UIElement)picker.PlacementTarget).Focus(); } };
        F<TextBox>("KeyName").TextChanged += delegate { if (!filling) { Key().Name = F<TextBox>("KeyName").Text; Changed(); } };
        F<TextBox>("ProfileName").TextChanged += delegate { if (!filling) { s.Current.Name = F<TextBox>("ProfileName").Text; Changed(); } };
        F<TextBox>("Target").TextChanged += delegate { if (!filling) { Key().Target = F<TextBox>("Target").Text; Changed(); } };
        F<TextBox>("Target").PreviewKeyDown += Capture;
        F<TextBox>("Search").TextChanged += delegate { Library(); };
        F<TextBox>("AppSearch").TextChanged += delegate { AppList(); };
        On("Undo", Undo); w.KeyDown += (o, e) => { if (e.Key == System.Windows.Input.Key.Z && Keyboard.Modifiers == ModifierKeys.Control && !(e.OriginalSource is TextBox)) { e.Handled = true; Undo(); } };
        On("Brand", () => { s.Logo = (s.Logo + 1) % Settings.Logos; Brand(); Save(); Say(T("Logo ") + T(Logos[s.Logo][0]) + T(". Dalším kliknutím přepneš na další.")); });
        On("Language", () => { s.English = !s.English; SaveNow(); Process.Start(Assembly.GetExecutingAssembly().Location, "--again"); Quit(); }); // every text is set while starting, so it starts again
        On("Version", () => Newer(true)); w.Activated += delegate { Newer(false); };
        Ticked("Startup", on => { Setup.StartsWithWindows = on; Say(on ? T("KEYMIGO se zapne samo se startem Windows, schované u hodin.") : T("KEYMIGO se už samo zapínat nebude.")); });
        On("Backup", BackupMenu); Ticked("Nap", on => { s.Nap = on; Changed(); });
        Ticked("Direct", on => { s.Direct = on; Listen(); if (!on) File.Delete(Path.Combine(Path.GetDirectoryName(file), "discord.klic")); Links(); Changed(); Say(!on ? T("Tlačítko Discordu už blikat nebude.") : discord != null ? T(AskDiscord) : T("Vlož Client ID svojí aplikace v Discordu. Jak ho získat, ukáže Návod.")); if (on && discord == null) F<TextBox>("DiscordApp").Focus(); });
        var typed = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        F<TextBox>("DiscordApp").TextChanged += delegate { Visible("DirectHint", F<TextBox>("DiscordApp").Text == ""); typed.Stop(); if (!filling) typed.Start(); };
        typed.Tick += delegate
        {
            typed.Stop(); string id = F<TextBox>("DiscordApp").Text.Trim(); if (id == s.DiscordApp) return;
            if (id != "" && !Discord.Valid(id)) { Say(T("Tohle není Client ID. Má 17 až 20 číslic a nic jiného."), true); return; }
            s.DiscordApp = id; Listen(); Links(); Changed(); if (discord != null) Say(T(AskDiscord));
        };
        On("DirectHelp", () => Run("https://github.com/Nortacz/KEYMIGO/blob/main/" + (Lang.English ? "README.md#connecting-discord" : "README.cs.md#propojen%C3%AD-s-discordem")));
        F<Slider>("Bright").ValueChanged += (o, e) => { if (drawing) return; s.Bright = (int)e.NewValue; Changed(); }; Draggable(F<Slider>("Bright"));
        On("Browse", Browse); On("Try", () => Press(sel, true));
        On("Clear", Clear);
        On("AddApp", () => { pick = game = false; View(true); }); On("Back", () => View(false)); On("FromDisk", FromDisk);
        On("Reconnect", () => { pad.Reconnect(); Say(T("Připojuju klávesnici.")); }); On("DeleteProfile", DeleteProfile);
        Chosen(F<RadioButton>("KnobVol"), () => Ready(false));
        Chosen(F<RadioButton>("KnobFrame"), () => Ready(true));
        Ticked("KnobReversed", on => { s.KnobReversed = on; Save(); });
        saver.Tick += delegate { SaveNow(); };
        w.Closing += (o, e) => {
            if (quitting) return;
            e.Cancel = true; w.Hide();
            if (!toldAboutTray) { toldAboutTray = true; tray.ShowBalloonTip(4000, T("KEYMIGO běží dál"), T("Tlačítka fungují, dokud je tu ikona. Vypneš ji pravým tlačítkem a Ukončit."), Forms.ToolTipIcon.None); }
        };
        app.SessionEnding += delegate { Quit(); };
    }

    // never "move" for things from outside: Explorer would then delete the original file
    static DragDropEffects Effect(DragEventArgs e)
    {
        if (e.Data.GetDataPresent(typeof(Item)) || e.Data.GetDataPresent(typeof(int))) return DragDropEffects.Move | DragDropEffects.Copy;
        if (!e.Data.GetDataPresent(DataFormats.FileDrop) && !e.Data.GetDataPresent(DataFormats.UnicodeText)) return DragDropEffects.None;
        return (e.AllowedEffects & DragDropEffects.Link) != 0 ? DragDropEffects.Link : e.AllowedEffects & DragDropEffects.Copy;
    }

    // what the key should do: opens by a click on an empty key, or by the right button on any
    void Menu(int i)
    {
        Select(i); if (F<DockPanel>("AppsView").IsVisible) View(false);
        menu = new ContextMenu { Style = (Style)w.FindResource("Menu"), PlacementTarget = keys[i], Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        Action<string, string, Action> add = (icon, text, f) => Entry(menu, icon, text, f);
        if (i > 5) foreach (bool frames in new[] { false, true }) { var k = Profile.Wheel(frames)[i - 6]; add(IconOf(k, false), NameOf(k), () => Put(new Item { Type = k.Type, Target = k.Target, Name = k.Name })); }
        add("\uE768", T("Spustit program"), () => { pick = true; game = false; View(true); Say(T("Vyber program. ") + Place(sel) + T(" ho pak spustí.")); });
        add("\uE8B7", T("Otevřít složku"), () => { string f = PickFolder(""); if (f != null) Put(new Item { Type = "dir", Target = f }); });
        add("\uE774", T("Otevřít web"), () => Put(new Item { Type = "web" }));
        add("\uE765", T("Klávesová zkratka"), () => Put(new Item { Type = "keys" }));
        add("\uE720", T("Vypnout a zapnout mikrofon"), () => Put(new Item { Type = "mic" }));
        add("\uE897", T("Tahák: co které tlačítko dělá"), () => Put(new Item { Type = "sheet" }));
        if (s.Profiles.Count > 1) add("\uE8AB", T("Přepnout profil"), () => Put(new Item { Type = "prof", Target = s.Profiles.First(p => p != s.Current).Id }));
        if (Key().Type != "none") add("\uE74D", T("Vyprázdnit"), Clear);
        menu.IsOpen = true;
    }
    void Entry(ContextMenu to, string icon, string text, Action f)
    {
        var d = new StackPanel { Orientation = Orientation.Horizontal }; var p = Icon(icon, 18); p.Margin = new Thickness(0, 0, 12, 0); d.Children.Add(p); d.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        var m = new MenuItem { Header = d, Style = (Style)w.FindResource("MenuRow") }; AutomationProperties.SetName(m, text); to.Items.Add(m);
        m.Click += delegate { w.Dispatcher.BeginInvoke(f, DispatcherPriority.Input); }; // after the menu has given the focus back
    }
    void Ready(bool frames) { var k = s.Current.Keys; k.RemoveRange(6, 3); k.AddRange(Profile.Wheel(frames)); Save(); Select(sel); Say(frames ? T("Kolečko teď posouvá video po snímcích.") : T("Kolečko teď mění hlasitost.")); }
    void Clear() { string was = NameOf(Key()); s.Current.Keys[sel] = new Btn(); Save(); Select(sel); Say(Place(sel) + " (" + was + T(") je vymazané. Zpátky ho dáš přes Vrátit změnu.")); }

    void On(string name, Action f) { F<Button>(name).Click += delegate { f(); }; }
    // Checked instead of Click, so screen readers can choose too
    void Chosen(RadioButton b, Action f) { b.Checked += delegate { if (!drawing) f(); }; }
    void Ticked(string name, Action<bool> f) { var b = F<CheckBox>(name); RoutedEventHandler h = delegate { if (!drawing) f(b.IsChecked == true); }; b.Checked += h; b.Unchecked += h; }
    Btn Key() { return s.Current.Keys[sel]; }
    void Lit(int c)
    {
        var k = Key(); k.Pressed = c; lit.Remove(k);
        if (!Tracked(k)) Say(c < 0 ? T("Po zmáčknutí se barva nezmění.") : k.Blink ? T("Po zmáčknutí jen krátce blikne.") : T("Po zmáčknutí změní barvu, dalším stiskem se vrátí."));
    }
    void Changed() { Save(); Draw(); }
    RadioButton Swatch(string group, int c, Action f)
    {
        var b = new RadioButton { Style = (Style)w.FindResource("Swatch"), GroupName = group, Tag = c, ToolTip = T(Palette.Names[c]), Background = Paint(Palette.Hex(c)) };
        AutomationProperties.SetName(b, T(Palette.Names[c])); Chosen(b, () => { f(); Changed(); }); return b;
    }

    // last in each row of colours; begin says which colour gets mixed and returns the present one
    RadioButton OwnColor(string group, Func<int> begin)
    {
        var b = new RadioButton { Style = (Style)w.FindResource("Swatch"), GroupName = group, Tag = Palette.Custom, ToolTip = T("Vlastní barva") }; AutomationProperties.SetName(b, T("Vlastní barva"));
        Action open = () => {
            var p = F<System.Windows.Controls.Primitives.Popup>("Picker"); if (p.IsOpen) return;
            int now = begin(); if (now < 0) now = s.Current.Color; bool own = now >= Palette.Custom; var tone = Palette.ToHsv(now);
            filling = true; F<Slider>("Hue").Value = tone[0]; F<Slider>("Sat").Value = own ? tone[1] : 1; F<Slider>("Val").Value = own ? tone[2] : 1; filling = false;
            Shades(); Mix(); Draw(); p.PlacementTarget = b; p.IsOpen = true; F<Slider>("Hue").Focus(); Say(T("Posouvej a koukej na klávesnici, barva se mění rovnou."));
        };
        b.Click += delegate { open(); }; Chosen(b, open); return b; // a click on the already chosen one opens it again
    }
    static readonly string[] Tones = { "Hue", "Sat", "Val" };
    int Tone() { return Palette.FromHsv(F<Slider>("Hue").Value, F<Slider>("Sat").Value, F<Slider>("Val").Value); }
    void Mix() { mixing.Stop(); mixed(Tone()); }
    void Shades()
    {
        double h = F<Slider>("Hue").Value, sat = F<Slider>("Sat").Value; Func<double, double, Color> at = (x, v) => (Color)ColorConverter.ConvertFromString(Palette.Hex(Palette.FromHsv(h, x, v)));
        F<Slider>("Sat").Background = new LinearGradientBrush(at(0, 1), at(1, 1), 0); F<Slider>("Val").Background = new LinearGradientBrush(at(sat, 0), at(sat, 1), 0);
    }
    void Mark(string row, int color)
    {
        foreach (RadioButton b in F<StackPanel>(row).Children)
        {
            bool own = (int)b.Tag == Palette.Custom; b.IsChecked = own ? color >= Palette.Custom : (int)b.Tag == color;
            if (own) b.Background = color >= Palette.Custom ? Paint(Palette.Hex(color)) : (Brush)w.FindResource("Rainbow");
        }
    }

    // a click anywhere on the slider can go on as a drag
    static void Draggable(Slider t)
    {
        t.PreviewMouseMove += (o, e) => { if (e.LeftButton == MouseButtonState.Pressed) t.RaiseEvent(new MouseButtonEventArgs(e.MouseDevice, e.Timestamp, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent, Source = t }); };
    }
    void Draggable(Button b, Func<object> data)
    {
        b.PreviewMouseLeftButtonDown += (o, e) => dragFrom = e.GetPosition(w);
        b.PreviewMouseMove += (o, e) => {
            if (e.LeftButton != MouseButtonState.Pressed || dragFrom == null || (e.GetPosition(w) - dragFrom.Value).Length < 8) return;
            dragFrom = null; // one press, one drag: Windows repeats the move right after the drop
            DragDrop.DoDragDrop(b, new DataObject(data()), DragDropEffects.Move | DragDropEffects.Copy); Draw();
        };
    }

    void Put(Item i)
    {
        var k = Key(); lit.Remove(k); if (Camera(k)) k.Color = -1; if (i.Type == "mic" || i.Type == "mute" || k.Type == "rec" || Camera(k)) k.Pressed = -1; if (i.Color >= 0) k.Color = i.Color; if (i.Pressed >= 0) { k.Pressed = i.Pressed; k.Blink = false; } k.Type = i.Type; k.Target = i.Target; k.Name = i.Name; Save(); Select(sel);
        Say(Place(sel) + T(": vloženo. ") + i.Hint);
        if (i.Target == "" && F<StackPanel>("TargetWrap").IsVisible) { F<TextBox>("Target").Focus(); Say(i.Type == "keys" ? T("Teď na velké klávesnici zmáčkni zkratku, která se má uložit.") : i.Type == "snd" ? T("Vyber dole zvuk ze souboru.") : T("Doplň dole, co se má otevřít.")); }
    }

    // fills the bottom panel for the selected key
    void Select(int i)
    {
        F<System.Windows.Controls.Primitives.Popup>("Picker").IsOpen = false; sel = i; var k = Key(); filling = true;
        bool target = k.Type == "snd" || k.Type == "dir" || k.Type == "web" || k.Type == "run" && !k.Target.StartsWith(@"shell:AppsFolder\") && !k.Target.Contains("://") || k.Type == "keys" && !k.Target.StartsWith("Media");
        string label = k.Type == "snd" ? T("Který zvuk") : k.Type == "dir" ? T("Která složka") : k.Type == "web" ? T("Adresa webu") : k.Type == "keys" ? T("Které klávesy (klikni a zmáčkni je)") : T("Který program");
        F<TextBlock>("TargetLabel").Text = label; AutomationProperties.SetName(F<TextBox>("Target"), label);
        F<TextBox>("Target").IsReadOnly = k.Type == "keys"; F<TextBox>("Target").Text = k.Type == "keys" ? Lang.Keys(k.Target) : k.Target; F<TextBox>("KeyName").Text = T(k.Name); F<TextBox>("ProfileName").Text = T(s.Current.Name); F<TextBox>("DiscordApp").Text = s.DiscordApp;
        Visible("TargetWrap", target); Visible("Browse", k.Type == "snd" || k.Type == "dir" || k.Type == "run"); Visible("ToWrap", k.Type == "prof"); Visible("NameWrap", k.Type != "none"); Visible("Empty", k.Type == "none"); Visible("PressedWrap", Lightable(k)); Visible("Blink", !Tracked(k)); Visible("DirectWrap", i < 6 && !target && Discord.Is(k)); F<FrameworkElement>("Colors").Visibility = i < 6 && s.Current.Effect == 0 ? Visibility.Visible : Visibility.Hidden; // the knob has no light, an effect no colours of keys
        F<TextBlock>("PressedLabel").Text = k.Type == "mic" ? T("Barva vypnutého mikrofonu") : k.Type == "mute" ? T("Barva ztlumeného zvuku") : k.Type == "rec" ? T("Barva při nahrávání") : k.Type == "snd" ? T("Barva, když zvuk hraje") : k.Type == "cam" ? T("Barva ve vysílání") : k.Type == "pre" ? T("Barva v předstřihu") : T("Barva po zmáčknutí"); F<StackPanel>("PressedColors").Children[0].Visibility = k.Mutes() != null ? Visibility.Collapsed : Visibility.Visible;
        Grid.SetColumn(F<StackPanel>("NameWrap"), target || k.Type == "prof" ? 2 : 0);
        filling = false; Draw();
    }
    void Visible(string n, bool on) { F<FrameworkElement>(n).Visibility = on ? Visibility.Visible : Visibility.Collapsed; }

    // reads a shortcut from the real keyboard; plain Tab still moves on
    void Capture(object o, KeyEventArgs e)
    {
        if (Key().Type != "keys") return;
        Key key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key; var m = Keyboard.Modifiers;
        if (key == System.Windows.Input.Key.Tab && (m & ~ModifierKeys.Shift) == 0) return;
        e.Handled = true;
        if (Combo.IsModifier(key)) return;
        string text = Combo.Format((m & ModifierKeys.Control) != 0, (m & ModifierKeys.Shift) != 0, (m & ModifierKeys.Alt) != 0,
            Keyboard.IsKeyDown(System.Windows.Input.Key.LWin) || Keyboard.IsKeyDown(System.Windows.Input.Key.RWin), key);
        if (Combo.Parse(text) == null) Say(T("Tuhle klávesu uložit neumím."), true); else { filling = true; F<TextBox>("Target").Text = Lang.Keys(text); filling = false; Key().Target = text; Changed(); Say(T("Uložená zkratka: ") + Lang.Keys(text) + "."); }
    }

    void Browse()
    {
        string f = Key().Type == "dir" ? PickFolder(Key().Target) : Key().Type == "snd" ? PickSound() : PickProgram(); if (f != null) F<TextBox>("Target").Text = f;
    }
    static string PickFolder(string from) { using (var d = new Forms.FolderBrowserDialog { SelectedPath = from, Description = T("Která složka se má otevřít?") }) return d.ShowDialog() == Forms.DialogResult.OK ? d.SelectedPath : null; }
    string PickSound() { var d = new Microsoft.Win32.OpenFileDialog { Title = T("Vyber zvuk"), Filter = Sounds.Filter }; return d.ShowDialog(w) == true ? d.FileName : null; }
    string PickProgram() { var d = new Microsoft.Win32.OpenFileDialog { Title = T("Vyber program"), Filter = T("Programy|*.exe;*.lnk") }; return d.ShowDialog(w) == true ? d.FileName : null; }

    void DeleteProfile()
    {
        var p = s.Current;
        if (MessageBox.Show(w, T("Smazat profil ") + NameOf(p) + T(" i s jeho tlačítky?"), T("Smazat profil"), MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        s.Profiles.Remove(p); Go(s.Profiles[0].Id);
    }

    void NewProfile()
    {
        var p = new Profile { Name = T("Profil ") + (s.Profiles.Count + 1), Color = new[] { 0, 2, 3 }[s.Profiles.Count % 3] };
        p.Keys = Enumerable.Range(0, 5).Select(_ => new Btn()).Concat(new[] { new Btn { Type = "prof", Target = s.Profiles[0].Id, Color = s.Profiles[0].Color } }).ToList();
        s.Profiles.Add(p); s.Fix(); sel = 0; Go(p.Id);
    }

    Sonar.Channel Heard(string ch) { var state = sonar.State; Sonar.Channel c; return state != null && state.TryGetValue(ch, out c) ? c : null; }
    bool? Muted(Btn k) { var c = Heard(k.Mutes()); return c == null ? (bool?)null : c.Muted; }
    string Label(Btn k)
    {
        string n = NameOf(k) + (unread && Discord.Is(k) ? T(" (nová zpráva)") : ""); bool? muted = k.Mutes() == null ? false : Muted(k); if (muted != true) return n + (muted == null ? T(" (Sonar neběží)") : "");
        return k.Type == "mic" ? n + T(" vypnutý") : n.StartsWith(T("Ztlumit:")) ? T("Ztlumeno:") + n.Substring(T("Ztlumit:").Length) : n + T(" (ztlumeno)");
    }
    FrameworkElement Sign(Btn k, double size) { return k.Type == "run" ? Picture(k.Target, NameOf(k), size) : Icon(IconOf(k, k.Mutes() != null && Muted(k) == true), size); }
    // what is written on a key, in the window and on the cheat sheet
    FrameworkElement Face(int i)
    {
        var k = s.Current.Keys[i]; var g = new DockPanel(); var top = Sign(k, 24);
        top.HorizontalAlignment = HorizontalAlignment.Left; DockPanel.SetDock(top, Dock.Top); g.Children.Add(top);
        var bottom = new DockPanel { VerticalAlignment = VerticalAlignment.Bottom }; g.Children.Add(bottom);
        var no = new TextBlock { Text = (i + 1).ToString(), FontSize = 12, VerticalAlignment = VerticalAlignment.Bottom }; DockPanel.SetDock(no, Dock.Right); bottom.Children.Add(no);
        bottom.Children.Add(new TextBlock { Text = Label(k), TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 36, VerticalAlignment = VerticalAlignment.Bottom });
        return g;
    }

    void Draw()
    {
        drawing = true;
        var p = s.Current; var state = sonar.State;
        asleep = Asleep(); Lights();
        F<Slider>("Bright").Value = s.Bright; F<TextBlock>("BrightLabel").Text = T("Jas světel: ") + s.Bright + " %"; F<CheckBox>("Nap").IsChecked = s.Nap; F<CheckBox>("Direct").IsChecked = s.Direct; Visible("DirectApp", s.Direct); F<CheckBox>("KnobReversed").IsChecked = s.KnobReversed;

        var tabs = F<WrapPanel>("Tabs"); bool focus = tabs.IsKeyboardFocusWithin; tabs.Children.Clear();
        foreach (var x in s.Profiles) { var y = x; var t = ProfilePill(x, "tabs", x == p, () => Go(y.Id)); tabs.Children.Add(t); if (focus && x == p) t.Focus(); }
        if (s.Profiles.Count < 5) { var n = new Button { Content = T("+  Nový profil") }; n.Click += delegate { NewProfile(); }; tabs.Children.Add(n); }

        for (int i = 0; i < 9; i++)
        {
            var k = p.Keys[i]; string color = i < 6 ? Palette.Hex(p.Effect > 0 ? Palette.All[i] : Tint(k)) : "#6B7486", name = Label(k);
            keys[i].BorderBrush = Paint(color); keys[i].Background = Paint(color, 0.22); keys[i].Tag = i == sel ? Brushes.White : Brushes.Transparent; keys[i].Opacity = k.Type == "none" ? 0.6 : 1;
            crosses[i].Visibility = k.Type == "none" ? Visibility.Collapsed : Visibility.Visible; AutomationProperties.SetName(crosses[i], T("Vymazat ") + Place(i).ToLower() + ": " + name);
            keys[i].Content = i < 6 ? Face(i) : Line(Sign(k, 18), name, Place(i), null); AutomationProperties.SetName(keys[i], Place(i) + ": " + name);
        }

        F<TextBlock>("Title").Text = Place(sel) + ": " + NameOf(Key());
        var to = F<WrapPanel>("To"); to.Children.Clear();
        foreach (var x in s.Profiles) { var y = x; to.Children.Add(ProfilePill(x, "to", x.Id == Key().Target, () => { Key().Target = y.Id; Changed(); })); }
        Mark("KeyColors", Key().Color);
        int after = Key().Mutes() != null && Key().Pressed < 0 ? Palette.Red : Key().Pressed; Mark("PressedColors", after);
        F<CheckBox>("Blink").IsChecked = Key().Blink; F<CheckBox>("Blink").IsEnabled = after >= 0;
        Mark("ProfileColors", p.Color);
        F<Button>("Effect").Content = T(Pad.Effects[p.Effect]); foreach (RadioButton b in F<WrapPanel>("EffectList").Children) b.IsChecked = (int)b.Tag == p.Effect;
        F<Slider>("EffectSpeed").Value = p.Speed; F<Slider>("EffectSpeed").IsEnabled = p.Effect > 0;
        F<Button>("DeleteProfile").IsEnabled = s.Profiles.Count > 1;

        bool loud = p.ByVolume(); F<RadioButton>("KnobVol").IsChecked = p.Turns(false); F<RadioButton>("KnobFrame").IsChecked = p.Turns(true);
        var c = state == null ? null : state[channel]; double v = !loud ? 1 : c == null ? 0 : c.Volume; var arc = F<System.Windows.Shapes.Ellipse>("Arc");
        arc.Stroke = Paint(loud && c != null && c.Muted ? Red : White); arc.StrokeDashArray = new DoubleCollection { v * 32.99, 100 }; // three quarters of the circle
        arc.Visibility = v > 0 ? Visibility.Visible : Visibility.Hidden;
        F<TextBlock>("KnobValue").Text = !loud ? WheelName(p) : c == null ? "?" : c.Muted ? T("Ticho") : Math.Round(c.Volume * 100) + " %"; F<TextBlock>("KnobValue").FontSize = loud ? 20 : 15;
        F<TextBlock>("KnobLabel").Text = T("Kolečko") + (loud ? ": " + ChannelName() : "");
        if (sheet.Visible) sheet.Fill(Sheet());
        drawing = false;
    }

    // Windows knows when a key or the mouse was last used, the pad included
    bool Asleep() { return s.Nap && Away(); }
    static bool Away()
    {
        var i = new LastInput { Size = 8 }; return GetLastInputInfo(ref i) && unchecked((uint)Environment.TickCount - i.Time) > NapAfter.TotalMilliseconds;
    }
    struct LastInput { public uint Size, Time; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput i);

    void Newer(bool clicked)
    {
        string file = Setup.Source; Version here = Setup.VersionOf(file), there = github != null && (here == null || github > here) ? github : here; bool newer = there != null && there > Setup.Mine; var b = F<Button>("Version"); bool offered = ("" + b.Content).StartsWith(T("Aktualizovat"));
        b.Content = newer ? T("Aktualizovat na ") + Setup.Show(there) : T("Verze ") + Setup.Show(Setup.Mine); b.BorderBrush = Paint(newer ? Palette.Hex(0) : "#303745");
        drawing = true; F<CheckBox>("Startup").IsChecked = Setup.StartsWithWindows; drawing = false; // Windows can switch it too
        if (!clicked || fetching) return;
        if (!newer) { Say(T("Dívám se na GitHub, jestli není nová verze.")); Look(true); }
        else if (!offered) Say(Offer(there));
        else if (there == here) Upgrade(file);
        else
        {
            fetching = true; Say(T("Stahuju KEYMIGO ") + Setup.Show(there) + T(" z GitHubu."));
            Aside(() => file = Setup.Fetch(there), bad => { fetching = false; if (bad == null) Upgrade(file); else Say(T("Stažení se nepovedlo: ") + bad, true); });
        }
    }
    static string Offer(Version v) { return T("Je tu nová verze ") + Setup.Show(v) + T(". Klikni na Aktualizovat, tlačítka ti zůstanou."); }
    void Upgrade(string file) { try { SaveNow(); Process.Start(file, "--update"); Say(T("Aktualizuju, KEYMIGO se za chvilku samo zapne.")); } catch (Exception e) { Say(T("Aktualizace se nespustila: ") + e.Message, true); } }

    // what is newest on GitHub; without a click it stays quiet, also when the computer is offline
    Version github; bool fetching;
    void Look(bool clicked)
    {
        if (fetching) return;
        Aside(() => github = Setup.OnGitHub() ?? github, bad => {
            Newer(false); if (!clicked) return;
            if (github != null && github > Setup.Mine) Say(Offer(github)); else if (bad != null) Say(T("GitHub teď neodpovídá. Zkontroluj internet a zkus to znovu."), true); else Say(T("Máš nejnovější verzi ") + Setup.Show(Setup.Mine) + ".");
        });
    }
    // slow work outside the window, then the rest back in it; null = it went well
    void Aside(Action work, Action<string> then) { ThreadPool.QueueUserWorkItem(delegate { string bad = null; try { work(); } catch (Exception e) { bad = e.Message; } w.Dispatcher.BeginInvoke(new Action(() => then(bad))); }); }

    void Links()
    {
        var all = F<TextBlock>("Links").Inlines; all.Clear();
        Action<string, string, bool> line = (name, state, ok) => {
            string status = T(state); bool wait = state == "hledám" || state == Discord.Near;
            all.Add(new Run("●  ") { Foreground = Paint(ok ? Palette.Hex(0) : wait ? Palette.Hex(3) : Red) });
            all.Add(new Run(name + ": " + status) { Foreground = Paint(ok || wait ? Quiet : "#FF8B96") });
        };
        line("KEYMIGO", pad.Status, pad.Connected); all.Add(new LineBreak()); line("Sonar", sonar.Status, sonar.State != null);
        if (obs.Status != Obs.Off && s.Profiles.Any(p => p.Keys.Any(k => k.Type == "rec" || k.Type == "scene" || Camera(k)))) { all.Add(new LineBreak()); line("OBS", obs.Status, obs.State != null); }
        if (discord != null) { all.Add(new LineBreak()); line("Discord", discord.Status, discord.Status == Discord.Ready); } else if (s.Direct) { all.Add(new LineBreak()); line("Discord", T("chybí Client ID"), false); }
    }

    void Library()
    {
        var box = F<StackPanel>("Library"); box.Children.Clear(); string q = Plain(F<TextBox>("Search").Text); var groups = Groups();
        if (q != "")
        {
            foreach (var g in groups) foreach (var i in g.Items) if (Plain(i.Title + " " + g.Title).Contains(q)) box.Children.Add(Row(i, g.Title));
            if (box.Children.Count == 0) box.Children.Add(Note(T("Nic takového v seznamu není. Zkus přidat aplikaci.")));
            return;
        }
        foreach (var g in groups)
        {
            var x = g; bool on = open == g.Title;
            var head = RowButton(g.App != null ? Picture(g.App.Target, g.Title, 18) : Icon(g.Icon, 18), g.Title, null, on ? "\uE70D" : "\uE76C"); AutomationProperties.SetName(head, g.Title + (on ? T(", rozbalené") : T(", sbalené")));
            head.Click += delegate { open = open == x.Title ? "" : x.Title; int at = box.Children.IndexOf(head); Library(); var same = box.Children.OfType<Button>().FirstOrDefault(b => (b.Tag as string) == x.Title); if (same != null) same.Focus(); };
            head.Tag = g.Title; box.Children.Add(head);
            if (!on) continue;
            foreach (var i in g.Items) box.Children.Add(i.Game == null ? Row(i, i.Sub) : GameRow(i));
            if (g.Play) { var r = RowButton(Icon("\uE710", 18), T("Přidat hru"), null, null); r.Margin = new Thickness(14, 0, 0, 0); r.Click += delegate { game = true; pick = false; View(true); Say(T("Vyber hru, kterou chceš mít ve skupině Hry.")); }; box.Children.Add(r); }
            if (g.App != null) { var r = RowButton(Icon("\uE74D", 18), T("Odebrat ze seznamu"), null, null); r.Margin = new Thickness(14, 0, 0, 0); r.Click += delegate { s.Apps.Remove(x.App); Save(); Library(); Say(x.Title + T(" už v seznamu není. Tlačítka, která ho používají, zůstala.")); }; box.Children.Add(r); }
        }
    }
    FrameworkElement GameRow(Item i)
    {
        var row = Row(i, ""); row.Padding = new Thickness(8, 5, 38, 5); var cross = new Button { Style = (Style)w.FindResource("Cross"), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = T("Odebrat ze skupiny Hry") };
        AutomationProperties.SetName(cross, T("Odebrat ") + i.Title); cross.Click += delegate { s.Games.Remove(i.Game); Save(); Library(); Say(i.Title + T(" už ve skupině Hry není. Na tlačítkách zůstala.")); };
        var both = new Grid(); both.Children.Add(row); both.Children.Add(cross); return both;
    }
    Button Row(Item i, string sub) { var b = RowButton(i.Type == "run" ? Picture(i.Target, i.Name, 18) : Icon(i.Icon, 18), i.Title, sub, null); b.Margin = new Thickness(14, 0, 0, 0); b.Click += delegate { Put(i); }; Draggable(b, () => i); return b; }

    void View(bool apps) { Visible("AppsView", apps); Visible("LibraryView", !apps); if (apps) { F<TextBox>("AppSearch").Text = ""; AppList(); F<TextBox>("AppSearch").Focus(); } else { Library(); F<Button>("AddApp").Focus(); } }

    void AppList()
    {
        var box = F<StackPanel>("AppList"); box.Children.Clear(); string q = Plain(F<TextBox>("AppSearch").Text);
        F<TextBlock>("AppsLabel").Text = game ? T("Hry ze Steamu a Epicu, pod nimi vše ostatní") : T("Aplikace v počítači");
        var from = game ? games.Concat(installed.Where(a => !games.Any(x => a.Target.EndsWith(x.Target)))) : installed;
        foreach (var a in from.Where(a => Plain(a.Name).Contains(q) && (pick || !(game ? s.Games : s.Apps).Any(x => x.Target == a.Target))))
        {
            var x = a; var b = RowButton(Icon(Letter(a.Name), 18), a.Name, null, "\uE710"); b.Click += delegate { Add(x); }; box.Children.Add(b);
            // hundreds of icons take a moment, so they come one by one behind the list
            w.Dispatcher.BeginInvoke(new Action(() => { var d = (DockPanel)b.Content; d.Children.RemoveAt(0); d.Children.Insert(0, RowIcon(Picture(x.Target, x.Name, 18))); }), DispatcherPriority.Background);
        }
        if (box.Children.Count == 0) box.Children.Add(Note(T("Takovou aplikaci tu nevidím. Zkus ji vybrat z disku.")));
    }
    void Add(AppEntry a) { if (pick) { pick = false; View(false); Put(new Item { Type = "run", Target = a.Target, Name = a.Name }); return; } if (game) { s.Games.Add(a); Save(); open = T("Hry"); F<TextBox>("Search").Text = ""; View(false); Say(a.Name + T(" je ve skupině Hry. Přetáhni ji odtud na tlačítko.")); return; } s.Apps.Add(a); Save(); open = a.Name; F<TextBox>("Search").Text = ""; View(false); Say(T("Aplikace ") + a.Name + T(" je v seznamu. Teď z ní přetáhni příkaz na tlačítko.")); }
    void FromDisk() { string f = PickProgram(); if (f != null) Add(new AppEntry { Name = Path.GetFileNameWithoutExtension(f), Target = f }); }

    // ---- small pieces ----
    RadioButton ProfilePill(Profile p, string group, bool on, Action f)
    {
        var c = new StackPanel { Orientation = Orientation.Horizontal };
        c.Children.Add(new System.Windows.Shapes.Ellipse { Width = 10, Height = 10, Margin = new Thickness(0, 0, 8, 0), Fill = Paint(Palette.Hex(p.Color)) }); c.Children.Add(new TextBlock { Text = NameOf(p) });
        var b = new RadioButton { Style = (Style)w.FindResource("Pill"), GroupName = group, Content = c, IsChecked = on }; AutomationProperties.SetName(b, T("Profil ") + NameOf(p)); Chosen(b, f); return b;
    }
    static FrameworkElement RowIcon(FrameworkElement i) { i.Margin = new Thickness(0, 0, 10, 0); return i; }
    static FrameworkElement Picture(string target, string name, double size)
    {
        var i = Drop.IconOf(target); if (i == null) return Icon(Letter(name), size);
        var p = new Image { Source = i, Width = size + 4, Height = size + 4, HorizontalAlignment = HorizontalAlignment.Left }; RenderOptions.SetBitmapScalingMode(p, BitmapScalingMode.HighQuality); return p;
    }
    Button RowButton(FrameworkElement icon, string title, string sub, string end) { var b = new Button { Style = (Style)w.FindResource("Row"), Content = Line(icon, title, sub, end) }; AutomationProperties.SetName(b, title); return b; }
    static DockPanel Line(FrameworkElement icon, string title, string sub, string end)
    {
        var d = new DockPanel(); d.Children.Add(RowIcon(icon));
        if (end != null) { var e = Icon(end, 12); DockPanel.SetDock(e, Dock.Right); d.Children.Add(e); }
        var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; t.Children.Add(new TextBlock { Text = title, TextTrimming = TextTrimming.CharacterEllipsis });
        if (!string.IsNullOrEmpty(sub)) t.Children.Add(new TextBlock { Text = sub, FontSize = 11, Foreground = Paint(Quiet), TextTrimming = TextTrimming.CharacterEllipsis });
        d.Children.Add(t); return d;
    }
    static string IconOf(Btn k, bool red)
    {
        switch (k.Type) { case "none": return "\uE710"; case "mic": return red ? "\uEC54" : "\uE720"; case "dir": return "\uE8B7"; case "web": return "\uE774"; case "prof": return "\uE8AB"; case "knob": return "\uE767"; case "mute": return red ? "\uE74F" : "\uE767"; case "vol": return k.Target == "mute" ? "\uE74F" : "\uE767"; case "sheet": return "\uE897"; case "snd": return "\uE8D6"; case "rec": return "\uE7C8"; case "scene": return "\uE8A9"; case "pre": case "cam": return "\uE714"; case "run": return k.Name.Trim() == "" ? "\uE768" : Letter(k.Name); default: return "\uE765"; }
    }
    // one character from the Windows icon font, or a letter badge for programs
    public static FrameworkElement Icon(string g, double size)
    {
        if (g[0] >= '\uE000' && g[0] <= '\uF8FF') return new TextBlock { Text = g, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = size, Width = size + 4, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        return new Border { Width = size + 4, Height = size + 4, CornerRadius = new CornerRadius(5), Background = Paint("#3F4A5F"), HorizontalAlignment = HorizontalAlignment.Left, Child = new TextBlock { Text = g, FontSize = size * 0.65, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
    }
    static TextBlock Note(string t) { return new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap, Foreground = Paint(Quiet), FontSize = 13, Margin = new Thickness(8) }; }
    public static Brush Paint(string hex, double opacity = 1) { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)) { Opacity = opacity }; }
    static string Plain(string t) { return new string(t.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD).Where(c => char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray()); }
    public void Say(string t, bool bad = false) { F<TextBlock>("Msg").Text = t; F<TextBlock>("Msg").Foreground = Paint(bad ? "#FF8B96" : Quiet); if (bad && !w.IsVisible) tray.ShowBalloonTip(4000, "KEYMIGO", t, Forms.ToolTipIcon.Warning); }

    static readonly string[][] Logos = { new[]{"A, bílá nožka","#B06BFF"}, new[]{"B, tyrkysová nožka","#35C9D6"}, new[]{"C, tlumená zelená nožka","#59BE94"}, new[]{"D, celé v přechodu","#B06BFF"} };
    void Brand()
    {
        var old = tray.Icon;
        using (var x = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo" + s.Logo + ".ico"))
        {
            tray.Icon = new Drawing.Icon(x, Forms.SystemInformation.SmallIconSize); x.Position = 0;
            var sizes = BitmapDecoder.Create(x, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames; w.Icon = sizes[0]; F<Image>("Logo").Source = sizes.OrderBy(f => f.PixelWidth).Last();
        }
        if (old != null) old.Dispose();
        F<System.Windows.Shapes.Ellipse>("Ring").Stroke = F<System.Windows.Shapes.Rectangle>("RingMark").Fill = Paint(Logos[s.Logo][1]);
    }

    void Tray()
    {
        Brand();
        tray.Text = "KEYMIGO"; tray.Visible = true; tray.DoubleClick += delegate { Open(); };
        tray.ContextMenu = new Forms.ContextMenu(new[] { new Forms.MenuItem(T("Otevřít"), delegate { Open(); }), new Forms.MenuItem(T("Ukončit"), delegate { Quit(); }) });
    }

    public void Quit()
    {
        if (quitting) return; quitting = true;
        sounds.Stop(); pad.Stop(); sonar.Stop(); obs.Stop(); if (discord != null) discord.Stop(); SaveNow();
        tray.Dispose(); app.Shutdown();
    }

    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int what, ref int value, int size);
}

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--test")) return SelfTest.Run();
        string data = Setup.Data(Setup.IsInstaller ? Setup.Installed ?? Setup.Default : AppDomain.CurrentDomain.BaseDirectory), file = Path.Combine(data, "nastaveni.json"); Lang.Pick(file);
        if (args.Contains("--uninstall")) return Setup.Uninstall();
        if (args.Contains("--copy")) return Setup.Copy(args.Last()); // these two are KEYMIGO asking itself for help as administrator
        if (args.Contains("--remove")) return Setup.Remove();
        if (Setup.IsInstaller) return args.Contains("--update") ? Setup.Update() : Setup.Run();
        bool first; var show = new EventWaitHandle(false, EventResetMode.AutoReset, "Keymigo.show", out first);
        for (int n = 0; !first && args.Contains("--again") && n < 100; n++) { show.Dispose(); Thread.Sleep(100); show = new EventWaitHandle(false, EventResetMode.AutoReset, "Keymigo.show", out first); } // the one in the other language is just leaving
        if (!first) { show.Set(); return 0; } // already running: just bring its window up
        try
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Directory.CreateDirectory(data); var deck = new Deck(app, file);
            ThreadPool.RegisterWaitForSingleObject(show, delegate { app.Dispatcher.BeginInvoke(new Action(deck.Open)); }, null, -1, false);
            var quit = new EventWaitHandle(false, EventResetMode.AutoReset, "Keymigo.quit"); // an installer asks for this
            ThreadPool.RegisterWaitForSingleObject(quit, delegate { app.Dispatcher.BeginInvoke(new Action(deck.Quit)); }, null, -1, true);
            if (!args.Contains("--tray")) deck.Open();
            if (args.Contains("--updated")) deck.Say(Lang.T("Hotovo, máš KEYMIGO ") + Setup.Show(Setup.Mine) + ".");
            return app.Run();
        }
        catch (Exception e) { MessageBox.Show(Lang.T("KEYMIGO se zastavilo: ") + e.Message + "\n\n" + e.StackTrace, "KEYMIGO", MessageBoxButton.OK, MessageBoxImage.Error); return 1; }
    }
}
