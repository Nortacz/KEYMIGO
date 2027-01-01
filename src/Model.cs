using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Input;

// Type: none, run (program), dir (folder), web, keys (shortcut), prof (profile id), mic, mute (Sonar channel to silence), knob (Sonar channel), vol (up, down or mute, for the knob), sheet, snd (sound file), rec (OBS recording), scene (OBS scene), pre and cam (number of a camera in OBS to put into preview, to cut to)
public class Btn { public string Type = "none"; public string Target = ""; public string Name = ""; public int Color = -1;
    // colour after a press, -1 = no change (red for what gets muted); Blink = only for a moment, otherwise until the next press
    public int Pressed = -1; public bool Blink;
    public string Mutes() { return Type == "mic" ? "chatCapture" : Type == "mute" ? Target : null; } // Sonar channel this key silences, null = none
}

public class Profile
{
    public string Id = Guid.NewGuid().ToString("N"); public string Name = ""; public int Color; public string Knob = "vol"; // Knob is read only from settings older than 1.8
    public int Effect, Speed = 3; // the pad's own light effect (its number in Pad.Effects) instead of the colours of the keys, 0 = none
    public const int Up = 6, Down = 7, Push = 8; public List<Btn> Keys = new List<Btn>(); // six keys, then the knob: turned right, turned left, pressed

    // the two ready-made ways for the knob: volume, or frame by frame
    public static List<Btn> Wheel(bool frames)
    {
        Func<string, string, string, Btn> make = (type, target, name) => new Btn { Type = type, Target = target, Name = name };
        return frames ? new List<Btn> { make("keys", "→", "Snímek vpřed"), make("keys", "←", "Snímek zpět"), make("keys", "Mezerník", "Přehrát / pauza") } : new List<Btn> { make("vol", "up", ""), make("vol", "down", ""), make("vol", "mute", "") };
    }
    public bool Turns(bool frames) { return Keys.Skip(6).Select(k => k.Type + k.Target).SequenceEqual(Wheel(frames).Select(k => k.Type + k.Target)); }
    public bool ByVolume() { return Keys[Up].Type == "vol" || Keys[Down].Type == "vol"; }

    // palette colour of a key; on = its state after a press, null = nobody knows it, so it stays dark
    public int Shade(Btn k, bool? on)
    {
        int pressed = k.Pressed < 0 && k.Mutes() != null ? Palette.Red : k.Pressed;
        return on == null ? Palette.Off : on.Value && pressed >= 0 ? pressed : k.Color < 0 ? Color : k.Color;
    }
    public int[] Lights(Func<Btn, bool?> on) { return Keys.Take(6).Select(k => Palette.Light(Shade(k, on(k)))).ToArray(); }
}

public class AppEntry { public string Name; public string Target; }

public static class Palette
{
    public const int Blue = 1, Purple = 2, White = 4, Off = 5, Red = 6; // red is offered only as the colour after a press
    public static readonly int[] All = { Red, 3, 0, Blue, 2, White }; // how a light effect looks on the screen
    public static readonly string[] Names = { "Zelená", "Modrá", "Fialová", "Oranžová", "Bílá", "Zhasnuto", "Červená" };
    static readonly string[] Screen = { "#3DEB7C", "#3F7BFF", "#B06BFF", "#FFA033", "#C9D0DC", "#303745", "#FF4655" };
    static readonly int[] Led = { 0x00FF00, 0x0000FF, 0x8000FF, 0xFF5000, 0xFFFFFF, 0x000000, 0xFF0000 };

    public const int Custom = 0x1000000; // the user's own colour is stored as Custom + RRGGBB
    public static bool Valid(int c) { return c >= 0 && c < Led.Length || c >= Custom && c < 2 * Custom; }
    public static string Hex(int c) { return c < Custom ? Screen[c] : "#" + (c - Custom).ToString("X6"); }
    // a light needs lower middle values than a screen, otherwise orange looks almost white
    public static int Light(int c)
    {
        if (c < Custom) return Led[c];
        Func<int, int> part = shift => (int)Math.Round(255 * Math.Pow((c >> shift & 255) / 255.0, 2.2)) << shift;
        return part(16) | part(8) | part(0);
    }
    // brightness of the whole pad in percent of what the eye sees
    public static int Dim(int led, int percent)
    {
        double by = Math.Pow(percent / 100.0, 2.2); Func<int, int> part = shift => (int)Math.Round((led >> shift & 255) * by) << shift; return part(16) | part(8) | part(0);
    }
    // hue 0-360, saturation and brightness 0-1
    public static int FromHsv(double h, double s, double v)
    {
        Func<int, int> part = n => { double k = (n + h / 60) % 6; return (int)Math.Round(255 * (v - v * s * Math.Max(0, Math.Min(1, Math.Min(k, 4 - k))))); };
        return Custom + (part(5) << 16 | part(3) << 8 | part(1));
    }
    public static double[] ToHsv(int c)
    {
        int rgb = Convert.ToInt32(Hex(c).Substring(1), 16); double r = rgb >> 16 & 255, g = rgb >> 8 & 255, b = rgb & 255, max = Math.Max(r, Math.Max(g, b)), d = max - Math.Min(r, Math.Min(g, b));
        double h = d == 0 ? 0 : max == r ? (g - b) / d + 6 : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
        return new[] { h * 60 % 360, max == 0 ? 0 : d / max, max / 255 };
    }
}

public class Settings
{
    // .NET forgets and changes the order of fields while running, and the same settings would then look changed; holding them keeps it
    static readonly System.Reflection.FieldInfo[] order = new[] { typeof(Settings), typeof(Profile), typeof(Btn), typeof(AppEntry) }.SelectMany(t => t.GetFields()).ToArray(); static Settings() { }
    public List<Profile> Profiles = new List<Profile>();
    public string Active = "";
    public List<AppEntry> Apps = new List<AppEntry>(), Games = new List<AppEntry>(); // Games = what the user picked for the group Hry
    public List<string> Offered = new List<string>(); // programs put into the list by themselves; what the user removes must not come back
    public bool KnobReversed;
    public const int Logos = 4; public int Logo = 2; // which colours of the logo
    public int Bright = 100; public bool English, Direct; public string DiscordApp = ""; // the Discord key blinks for a direct message, through the user's own application
    public bool Nap; // Nap = dark while nobody is at the computer, only for those who ask for it
    [ScriptIgnore] public string Rescued; // day of the backup used instead of an unreadable file

    [ScriptIgnore] public Profile Current { get { return Profiles.FirstOrDefault(p => p.Id == Active) ?? Profiles[0]; } }

    public void Offer(List<AppEntry> installed)
    {
        foreach (string n in new[] { "DaVinci Resolve", "Firefox", "Discord", "OBS Studio" })
        {
            var f = installed.FirstOrDefault(i => i.Name.StartsWith(n, StringComparison.OrdinalIgnoreCase)); if (f == null || Offered.Contains(n)) continue;
            Offered.Add(n); if (!Apps.Any(a => a.Name == f.Name)) Apps.Add(f);
        }
    }

    // the profile for sounds comes once; when the user deletes it, it stays away
    public void OfferSounds()
    {
        if (Offered.Contains("Zvuky") || Profiles.Count > 4) return; Offered.Add("Zvuky");
        Profiles.Add(new Profile { Name = "Zvuky", Color = 3, Keys = Enumerable.Range(0, 5).Select(_ => new Btn { Type = "snd" }).Concat(new[] { new Btn { Type = "prof", Target = Profiles[0].Id, Color = Profiles[0].Color } }).ToList() });
    }

    // after KEYMIGO moved to another folder: sounds that are not where they were are looked for among ours
    public void FindSounds(string folder)
    {
        foreach (var k in Profiles.SelectMany(p => p.Keys).Where(k => k.Type == "snd" && k.Target != "" && !File.Exists(k.Target)))
        { string here = Path.Combine(folder, Path.GetFileName(k.Target)); if (File.Exists(here)) k.Target = here; }
    }

    // makes hand-edited or older files safe to use
    public void Fix()
    {
        Profiles = (Profiles ?? new List<Profile>()).Where(p => p != null).ToList();
        if (Profiles.Count == 0) throw new InvalidDataException("no profiles");
        Apps = (Apps ?? new List<AppEntry>()).Where(a => a != null && !string.IsNullOrEmpty(a.Name) && !string.IsNullOrEmpty(a.Target)).ToList();
        Games = (Games ?? new List<AppEntry>()).Where(a => a != null && !string.IsNullOrEmpty(a.Name) && !string.IsNullOrEmpty(a.Target)).ToList();
        Offered = Offered ?? new List<string>();
        if (Logo < 0 || Logo >= Logos) Logo = 2; if (Bright < 20 || Bright > 100) Bright = 100; if (!Discord.Valid(DiscordApp)) DiscordApp = "";
        foreach (var p in Profiles)
        {
            p.Id = p.Id ?? Guid.NewGuid().ToString("N"); p.Name = p.Name ?? "";
            if (!Palette.Valid(p.Color)) p.Color = Palette.White;
            if (!Pad.Effects.ContainsKey(p.Effect)) p.Effect = 0; p.Speed = Math.Max(0, Math.Min(4, p.Speed));
            var all = (p.Keys ?? new List<Btn>()).Select(k => k ?? new Btn()).ToList();
            p.Keys = all.Concat(Enumerable.Range(0, 6).Select(_ => new Btn())).Take(6).Concat(all.Count < 9 ? Profile.Wheel(p.Knob == "frame") : all.Skip(6).Take(3)).ToList();
            foreach (var k in p.Keys)
            {
                k.Type = k.Type ?? "none"; k.Target = k.Target ?? ""; k.Name = k.Name ?? "";
                if (!Palette.Valid(k.Color)) k.Color = -1;
                if (!Palette.Valid(k.Pressed)) k.Pressed = -1;
            }
        }
    }

    public static Settings Parse(string json) { var s = new JavaScriptSerializer().Deserialize<Settings>(json); if (s == null) throw new InvalidDataException("empty"); s.Fix(); return s; }

    // a missing or damaged file is replaced by the newest backup, null = no usable one; the damaged file is kept next to it as .poskozeno
    public static Settings Load(string path)
    {
        if (File.Exists(path)) { string json = File.ReadAllText(path); try { return Parse(json); } catch (Exception) { File.Copy(path, path + ".poskozeno", true); } }
        foreach (var b in Backups(path)) try { var s = Parse(File.ReadAllText(b.Value)); s.Rescued = Day(b.Key); return s; } catch (Exception) { } // try an older one
        return null;
    }

    // ---- backups: how things were at the end of each of the last ten days with a change ----
    const string DayFile = "yyyy-MM-dd";
    static string Folder(string path) { return Path.Combine(Path.GetDirectoryName(path), "zalohy"); }
    public static string Day(DateTime d) { return d.ToString(Lang.English ? "d MMMM yyyy" : "d. M. yyyy", CultureInfo.InvariantCulture); }
    public static List<KeyValuePair<DateTime, string>> Backups(string path)
    {
        var all = new List<KeyValuePair<DateTime, string>>(); DateTime d; if (!Directory.Exists(Folder(path))) return all;
        foreach (string f in Directory.GetFiles(Folder(path), "*.json")) if (DateTime.TryParseExact(Path.GetFileNameWithoutExtension(f), DayFile, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) all.Add(new KeyValuePair<DateTime, string>(d, f));
        return all.OrderByDescending(x => x.Key).ToList();
    }
    public void Backup(string path, DateTime day)
    {
        Directory.CreateDirectory(Folder(path)); Save(Path.Combine(Folder(path), day.ToString(DayFile, CultureInfo.InvariantCulture) + ".json"));
        foreach (var old in Backups(path).Skip(10)) File.Delete(old.Value);
    }

    public string Json() { return new JavaScriptSerializer().Serialize(this); }
    public void Save(string path)
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(Json())).ToArray();
        using (var f = new FileStream(path + ".tmp", FileMode.Create)) { f.Write(bytes, 0, bytes.Length); f.Flush(true); } // really on the disk, so a power cut cannot leave an empty file
        if (File.Exists(path)) File.Replace(path + ".tmp", path, null); else File.Move(path + ".tmp", path);
    }
}

// Shortcuts written like "Ctrl + Shift + M".
public static class Combo
{
    static readonly Dictionary<string, Key> Names = new Dictionary<string, Key>(StringComparer.OrdinalIgnoreCase) {
        {"Ctrl",Key.LeftCtrl},{"Shift",Key.LeftShift},{"Alt",Key.LeftAlt},{"Win",Key.LWin},
        {"Mezerník",Key.Space},{"Enter",Key.Return},{"Esc",Key.Escape},{"Backspace",Key.Back},{"PageUp",Key.PageUp},{"PageDown",Key.PageDown},
        {"←",Key.Left},{"→",Key.Right},{"↑",Key.Up},{"↓",Key.Down},{"Plus",Key.OemPlus},{"Minus",Key.OemMinus},{"Čárka",Key.OemComma},{"Tečka",Key.OemPeriod} };
    static readonly HashSet<Key> Modifiers = new HashSet<Key> { Key.LeftCtrl, Key.RightCtrl, Key.LeftShift, Key.RightShift, Key.LeftAlt, Key.RightAlt, Key.LWin, Key.RWin };
    static readonly HashSet<Key> Extended = new HashSet<Key> { Key.Left, Key.Right, Key.Up, Key.Down, Key.Home, Key.End, Key.PageUp, Key.PageDown, Key.Insert, Key.Delete, Key.LWin,
        Key.Divide, Key.PrintScreen, Key.MediaPlayPause, Key.MediaNextTrack, Key.MediaPreviousTrack, Key.MediaStop };

    public static bool IsModifier(Key k) { return Modifiers.Contains(k); }

    public static string Format(bool ctrl, bool shift, bool alt, bool win, Key key)
    {
        var parts = new List<string>();
        if (win) parts.Add("Win"); if (ctrl) parts.Add("Ctrl"); if (alt) parts.Add("Alt"); if (shift) parts.Add("Shift");
        string n = Names.FirstOrDefault(x => x.Value == key).Key;
        if (n == null) n = key >= Key.D0 && key <= Key.D9 ? ((int)key - (int)Key.D0).ToString(CultureInfo.InvariantCulture) : key.ToString();
        parts.Add(n);
        return string.Join(" + ", parts);
    }

    public static List<Key> Parse(string text)
    {
        var keys = new List<Key>();
        foreach (string raw in (text ?? "").Split('+'))
        {
            string s = raw.Trim(); Key k;
            if (s.Length == 1 && s[0] >= '0' && s[0] <= '9') k = Key.D0 + (s[0] - '0');
            else if (!Names.TryGetValue(s, out k) && (s.Length == 0 || !char.IsLetter(s[0]) || !Enum.TryParse(s, true, out k) || KeyInterop.VirtualKeyFromKey(k) == 0)) return null;
            keys.Add(k);
        }
        return keys;
    }

    public static bool Send(string text, int hold = 0)
    {
        var keys = Parse(text); if (keys == null) return false;
        if (keys.Count == 2 && keys[0] == Key.LWin && keys[1] == Key.L) return LockWorkStation(); // Windows refuses this one as key presses
        // what the user holds on the keyboard must not get into the shortcut: Delete with Shift is something else
        if (!text.StartsWith("Media")) foreach (Key k in Modifiers.Except(keys)) if (GetAsyncKeyState(KeyInterop.VirtualKeyFromKey(k)) < 0) Press(k, 2);
        foreach (Key k in keys) Press(k, 0);
        Thread.Sleep(hold); // OBS and games only look at the keyboard now and then and would miss a shorter press
        for (int i = keys.Count - 1; i >= 0; i--) Press(keys[i], 2);
        return true;
    }

    static void Press(Key k, uint up)
    {
        byte vk = (byte)KeyInterop.VirtualKeyFromKey(k);
        keybd_event(vk, (byte)MapVirtualKey(vk, 0), up | (Extended.Contains(k) ? 1u : 0u), UIntPtr.Zero);
    }

    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("user32.dll")] static extern bool LockWorkStation();
}

// Ready-made shortcuts of programs we know, matched by the program's name: title|shortcut, then for some red (stays red until the next press)|what to do in the program first.
public static class Known
{
    static readonly string[][] Table = {
        new[]{"DaVinci Resolve","Střih|Ctrl + B","Smazat i mezeru|Delete","Zpět|Ctrl + Z","Značka|M","Přichytávání|N","Přehrát / pauza|Mezerník","Uložit projekt|Ctrl + S"},
        new[]{"Firefox","Nový panel|Ctrl + T","Zavřít panel|Ctrl + W","Vrátit zavřený panel|Ctrl + Shift + T","Anonymní okno|Ctrl + Shift + P"},
        new[]{"Discord","Ztlumit mikrofon|Ctrl + Shift + M","Ztlumit všechno|Ctrl + Shift + D"},
        new[]{"Google Chrome","Nový panel|Ctrl + T","Zavřít panel|Ctrl + W","Vrátit zavřený panel|Ctrl + Shift + T","Anonymní okno|Ctrl + Shift + N"},
        new[]{"VLC","Přehrát / pauza|Mezerník","Celá obrazovka|F"},
        new[]{"Visual Studio Code","Paleta příkazů|Ctrl + Shift + P","Uložit|Ctrl + S"},
        new[]{"Total Commander","Kopírovat|F5","Přesunout|F6","Nová složka|F7"},
        new[]{"Průzkumník souborů","Nová složka|Ctrl + Shift + N","Přejmenovat|F2"} };

    public static IEnumerable<string[]> For(string app)
    {
        var row = Table.FirstOrDefault(t => new[] { t[0], Lang.T(t[0]) }.Any(n => app.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0));
        return row == null ? Enumerable.Empty<string[]>() : row.Skip(1).Select(c => c.Split('|'));
    }

    static readonly string[] Launchers = { "Steam", "Epic Games Launcher" };
    public static IEnumerable<AppEntry> Shops(List<AppEntry> installed) { return Launchers.Select(n => installed.FirstOrDefault(i => i.Name.Equals(n, StringComparison.OrdinalIgnoreCase))).Where(i => i != null); }

    public static IEnumerable<string> AllShortcuts() { return Table.SelectMany(t => t.Skip(1)).Select(c => c.Split('|')[1]); }
}
