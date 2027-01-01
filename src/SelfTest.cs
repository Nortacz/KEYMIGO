using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Input;

// KEYMIGO.exe --test : checks the logic without touching the pad or Sonar
public static class SelfTest
{
    static int bad;
    static void Is(bool ok, string what) { Console.WriteLine((ok ? "ok   " : "FAIL ") + what); if (!ok) bad++; }

    public static int Run()
    {
        var p = new Profile { Color = Palette.Blue }; for (int i = 0; i < 6; i++) p.Keys.Add(new Btn());
        Func<bool?, int[]> lights = muted => p.Lights(k => k.Type == "mic" ? muted : k.Name == "on");
        Is(lights(false).All(c => c == 0x0000FF), "empty blue profile lights every key blue");
        p.Keys[0].Type = "mic"; p.Keys[1].Color = 0;
        Is(lights(true)[0] == 0xFF0000 && lights(true)[2] == 0x0000FF, "muted microphone is red, others stay");
        Is(lights(false)[0] == 0x0000FF, "live microphone has its own colour");
        Is(lights(null)[0] == 0, "unknown microphone is dark");
        Is(lights(false)[1] == 0x00FF00, "own key colour beats the profile");
        var hush = Settings.Parse("{\"Profiles\":[{\"Color\":1,\"Keys\":[{\"Type\":\"mute\",\"Target\":\"game\"},{\"Type\":\"mute\",\"Target\":\"aux\"},{\"Type\":\"mic\"},{}]}]}").Current;
        Is(string.Join(",", hush.Keys.Take(4).Select(k => k.Mutes() ?? "-")) == "game,aux,chatCapture,-" && hush.Lights(k => k.Mutes() == "game").SequenceEqual(new[] { 0xFF0000, 255, 255, 255, 255, 255 }) && hush.Lights(k => k.Mutes() == null ? false : (bool?)null)[1] == 0, "each channel is muted by its own key, red only for the muted one");
        p.Keys[0].Pressed = 2; p.Keys[1].Pressed = 3; p.Keys[1].Name = p.Keys[2].Name = "on";
        Is(lights(true)[0] == 0x8000FF && lights(false)[1] == 0xFF5000, "a pressed key takes its other colour");
        Is(lights(false)[2] == 0x0000FF, "a pressed key without another colour stays");
        Is(Settings.Parse("{\"Profiles\":[{\"Keys\":[{\"Type\":\"web\"},{\"Pressed\":99}]}]}").Current.Keys.Take(2).All(k => k.Pressed == -1 && !k.Blink), "older settings change no colour after a press");

        Is(Enumerable.Range(0, 4096).All(i => { int c = Palette.Custom + (i * 4093 & 0xFFFFFF); var x = Palette.ToHsv(c); return Palette.FromHsv(x[0], x[1], x[2]) == c; }), "an own colour comes back from the sliders the same");
        Is(Palette.FromHsv(0, 1, 1) == Palette.Custom + 0xFF0000 && Palette.FromHsv(360, 1, 1) == Palette.Custom + 0xFF0000 && Palette.Light(Palette.Custom + 0xFF8000) == 0xFF3800 && Palette.Hex(Palette.Custom + 0xFF) == "#0000FF", "own colours reach the screen and the pad");
        Is(Settings.Parse("{\"Profiles\":[{\"Color\":16777471,\"Keys\":[{\"Color\":33554432}]}]}").Current.Lights(k => false)[0] == 0x0000FF, "an own colour is kept, a broken one is dropped");
        Is(Settings.Parse("{\"Logo\":9,\"Profiles\":[{}]}").Logo == 2 && Settings.Parse("{\"Logo\":3,\"Profiles\":[{}]}").Logo == 3, "a chosen logo is kept, an unknown one is dropped");
        Is(Pad.StillOurs(0, new byte[] { 1, 0, 12 }) && Pad.StillOurs(5, new byte[] { 1, 0, 6 }) && !Pad.StillOurs(0, new byte[] { 1, 0, 6 }), "the pad's true state is not replaced by ours");
        Func<string, Settings> read = one => Settings.Parse("{\"Profiles\":[" + one + "]}"); Func<Settings, string> wheel = x => string.Join("|", x.Current.Keys.Skip(6).Select(k => k.Type + " " + k.Target));
        Is(wheel(read("{\"Knob\":\"frame\",\"Keys\":[{}]}")) == "keys →|keys ←|keys Mezerník" && wheel(read("{\"Knob\":\"vol\"}")) == "vol up|vol down|vol mute" && read("{}").Current.Turns(false), "in older settings the knob keeps doing what it did");
        var mine = read("{\"Knob\":\"frame\"}"); mine.Current.Keys[Profile.Up] = new Btn { Type = "keys", Target = "Ctrl + Z" }; mine.Current.Keys[Profile.Push] = new Btn(); mine = Settings.Parse(mine.Json());
        Is(wheel(mine) == "keys Ctrl + Z|keys ←|none " && !mine.Current.Turns(true) && !mine.Current.ByVolume() && mine.Current.Lights(k => false).Length == 6, "own commands on the knob are kept and it has no light");
        Is(Setup.VersionOf(System.Reflection.Assembly.GetExecutingAssembly().Location) == Setup.Mine && Setup.VersionOf(@"C:\Windows\explorer.exe") == null && !Setup.IsInstaller, "the version is readable from the file, other programs are refused");
        string tag = "https://github.com/Nortacz/KEYMIGO/releases/tag/v";
        Is(Setup.Tag(tag + "1.9.0") == new Version(1, 9, 0, 0) && Setup.Tag(tag + "1.10.0") > Setup.Tag(tag + "1.9.9") && Setup.Tag(tag + "beta") == null && Setup.Tag("https://example.com/releases/tag/v9.0.0") == null && Setup.Tag(null) == null, "the version on GitHub is read, anything else is refused");
        Is(Setup.Show(new Version(1, 9, 1, 0)) == "1.9.1" && Setup.Show(new Version(1, 9, 1, 2)) == "1.9.1.2", "a trial version shows all its numbers");
        string programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), profile = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Is(Setup.Data(programs + @"\KEYMIGO\") == profile + @"\KEYMIGO" && Setup.Data(@"D:\Hry\KEYMIGO") == @"D:\Hry\KEYMIGO" && Setup.Data(programs + @" jine\KEYMIGO") == programs + @" jine\KEYMIGO" && Setup.Copy(@"D:\Hry\KEYMIGO") == 1, "in Program Files the settings live in the user's folder, elsewhere next to the app");
        var moved = read("{\"Keys\":[{\"Type\":\"snd\",\"Target\":\"Q:\\\\pryc\\\\explorer.exe\"},{\"Type\":\"snd\",\"Target\":\"Q:\\\\pryc\\\\neni.mp3\"}]}"); moved.FindSounds(@"C:\Windows");
        Is(moved.Current.Keys[0].Target == @"C:\Windows\explorer.exe" && moved.Current.Keys[1].Target == @"Q:\pryc\neni.mp3", "sounds are found again after moving, unknown ones are left alone");
        Is(Deck.Glow(0) == 0 && Deck.Glow(0.4) == 40 && Deck.Glow(0.9) == 100 && Deck.Glow(1.7) == 100 && Deck.Glow(2) == 70 && Deck.Glow(2.45) == 0 && Deck.Glow(8.75) == 100 && Deck.Glow(10) == -1, "four slow breaths in ten seconds, then red");
        Is(Palette.Dim(0xFF5000, 100) == 0xFF5000 && Palette.Dim(0xFFFFFF, 50) == 0x373737 && Palette.Dim(0x00FF00, 20) == 0x000700, "brightness of the whole pad");
        Is(Pad.KeyFrame(7, 0x6B).SequenceEqual(new byte[] { 16, 7, 28, 0, 0, 0, 0, 32, 0, 0x6B, 0 }), "key frame");
        Is(Pad.ColorFrame(9, 0xFF8001).SequenceEqual(new byte[] { 20, 3, 27, 0, 0, 0, 0, 255, 128, 1 }), "colour frame");

        Is(Combo.Parse("Ctrl + Shift + M").SequenceEqual(new[] { Key.LeftCtrl, Key.LeftShift, Key.M }), "shortcut is read");
        Is(Combo.Parse("5")[0] == Key.D5 && Combo.Parse("mezerník")[0] == Key.Space && Combo.Parse("→")[0] == Key.Right, "digit, Czech name and arrow are read");
        Is(Combo.Parse("") == null && Combo.Parse("Ctrl + ") == null && Combo.Parse("Ctrl + blbost") == null && Combo.Parse("Ctrl + 99") == null, "nonsense shortcut is refused");
        Is(Known.AllShortcuts().Concat(new[] { "MediaPlayPause", "MediaNextTrack", "Win + Shift + S", "Win + D", "Win + L", "←", "→" }).All(c => Combo.Parse(c) != null), "every ready-made shortcut can be sent");
        foreach (Key k in new[] { Key.A, Key.D0, Key.F5, Key.Space, Key.Return, Key.OemPlus, Key.OemComma, Key.NumPad3, Key.PageDown, Key.Oem3 })
            if (Combo.Parse(Combo.Format(true, true, true, true, k)) == null || Combo.Parse(Combo.Format(true, true, true, true, k)).Last() != k) Is(false, "captured key survives saving: " + k);

        Is(Sonar.Step(0.99, 3) == 1 && Sonar.Step(0.03, -3) == 0.01 && Sonar.Step(0.01, 1) == 0.03 && Sonar.Step(0.5, 2) == 0.54, "volume stays between 1 and 100 %");
        Is(Known.For("DaVinci Resolve").Any() && !Known.For("Spotify").Any(), "known programs are found by name");

        var menu = new Settings { Apps = { new AppEntry { Name = "Firefox", Target = "a" } } }; var there = new[] { "Discord", "Firefox", "OBS Studio (64bit)", "Steam" }.Select(n => new AppEntry { Name = n, Target = n }).ToList();
        menu.Offer(there); bool added = string.Join(",", menu.Apps.Select(a => a.Name)) == "Firefox,Discord,OBS Studio (64bit)" && menu.Apps[0].Target == "a"; menu.Apps.RemoveAt(2); menu.Offer(there);
        Is(added && menu.Apps.Count == 2, "OBS gets into the list by itself, and once removed it stays away");

        var shops = new[] { "EA", "Epic Games Launcher", "Steam", "Steam Support Center", "XBOX" }.Select(n => new AppEntry { Name = n, Target = n }).ToList();
        Is(string.Join(",", Known.Shops(shops).Select(a => a.Name)) == "Steam,Epic Games Launcher" && !Known.Shops(there.Take(2).ToList()).Any(), "of game launchers only Steam and Epic are offered");

        Is(Obs.Answer("supersecretpassword", "lM1GncleQOaCu9lT1yeUZhFYnqhsLLP1G5lAGo3ixaI=", "+IxH4CnCiqpX1rM9scsNynZzbOe4KhDeYcTNS3PDaeY=") == "1Ct943GAT+6YQUUX47Ia/ncufilbe6+oD6lY+5kaCu4=", "OBS gets the right answer to its password question");
        var room = new Settings { Profiles = { new Profile { Name = "A" } } }; room.OfferSounds(); bool came = room.Profiles.Count == 2 && room.Profiles[1].Keys.Count == 6 && room.Profiles[1].Keys[0].Type == "snd" && room.Profiles[1].Keys[5].Target == room.Profiles[0].Id;
        room.Profiles.RemoveAt(1); room.OfferSounds(); Is(came && room.Profiles.Count == 1, "the profile for sounds comes once and stays away when deleted");
        var air = new Obs.Now { Scene = "B", Preview = "A", Scenes = new[] { "A", "B", "C" } };
        var desk = new Profile { Keys = Enumerable.Range(0, 6).Select(n => new Btn { Type = n < 3 ? "pre" : "cam", Target = (n % 3 + 1).ToString(), Color = Palette.Off, Pressed = n < 3 ? 0 : Palette.Red }).ToList() };
        Is(desk.Lights(k => air.Lit(k)).SequenceEqual(new[] { 0x00FF00, 0, 0, 0, 0xFF0000, 0 }), "the camera in preview is green and the one on air red");
        Is(desk.Lights(k => null).All(c => c == 0) && new[] { "4", "0", "" }.All(n => !air.Lit(new Btn { Type = "cam", Target = n }) && !new Obs.Now().Lit(new Btn { Type = "pre", Target = n })), "without OBS and without a scene a camera stays dark");
        var glow = Settings.Parse("{\"Profiles\":[{\"Effect\":8,\"Speed\":9},{\"Effect\":12},{}]}");
        Is(string.Join(" ", glow.Profiles.Select(x => x.Effect + "/" + x.Speed)) == "8/4 0/3 0/3" && Settings.Parse(glow.Json()).Profiles[0].Effect == 8, "a chosen light effect is kept and an unknown one gives the colours back");
        Is(Pad.EffectLight(new[] { 4, 3, 2 }).SequenceEqual(new byte[] { 1, 0, 4, 3, 2, 1, 0, 8, 255, 255, 255 }), "a light effect goes to the pad with its brightness and speed");
        var quiet = Enumerable.Range(0, 4800).Select(i => (short)(500 * Math.Sin(i / 8.0))).ToArray(); var loud = quiet.Select(v => (short)(v * 60)).ToArray(); Sounds.Level(quiet); Sounds.Level(loud);
        Is(Math.Abs(quiet.Max(v => (int)v) - loud.Max(v => (int)v)) < 900 && loud.Max(v => (int)v) < 7000, "quiet and loud sounds come out about the same");

        Is(Discord.Is(new Btn { Type = "run", Target = @"shell:AppsFolder\com.squirrel.Discord.Discord" }) && !Discord.Is(new Btn { Type = "run", Target = "firefox" }) && !Discord.Is(new Btn { Type = "mute", Target = "chatRender", Name = "Discord" }) && !Settings.Parse("{\"Profiles\":[{}]}").Direct, "only the key that starts Discord can blink for a message, and only when asked to");
        Is(Discord.Valid("123456789012345678") && !Discord.Valid("") && !Discord.Valid(null) && !Discord.Valid("12345678901234567&a=1") && !Discord.Valid("1234567890") && Settings.Parse("{\"Profiles\":[{}],\"DiscordApp\":\"x\"}").DiscordApp == "", "only a number can be the user's Discord application");
        string own = Path.Combine(Path.GetTempPath(), "keymigo-test-" + Guid.NewGuid().ToString("N")), f = Path.Combine(own, "nastaveni.json"); Directory.CreateDirectory(own);
        try
        {
            var s = new Settings { Active = p.Id, KnobReversed = true };
            p.Name = "Žluťoučký \"kůň\""; s.Profiles.Add(p); s.Apps.Add(new AppEntry { Name = "X", Target = @"C:\x.exe" }); s.Save(f); s.Save(f);
            var r = Settings.Load(f);
            Is(r.Current.Name == p.Name && r.Current.Keys[0].Type == "mic" && r.KnobReversed && r.Apps[0].Target == @"C:\x.exe", "settings survive saving and loading");
            var back = new PadBackup { Profile = 2, Light = Enumerable.Range(1, 11).Select(i => (byte)(i * 20)).ToArray(), Rgb = new byte[30] };
            File.WriteAllText(f, new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(back));
            Is(Pad.LoadBackup(f).Profile == 2 && Pad.LoadBackup(f).Light.SequenceEqual(back.Light), "the pad's original state survives a restart");
            File.WriteAllText(f, "{ poškozené");
            Is(Pad.LoadBackup(f) == null, "half-written pad state is ignored");
            string lib = Path.Combine(own, "steamapps"); Directory.CreateDirectory(lib); File.WriteAllText(Path.Combine(lib, "libraryfolders.vdf"), "\"0\" { \"path\"\t\t\"" + own.Replace(@"\", @"\\") + "\" }");
            Action<int, string, int> game = (id, name, state) => File.WriteAllText(Path.Combine(lib, "appmanifest_" + id + ".acf"), "\"AppState\"\n{\n\t\"appid\"\t\t\"" + id + "\"\n\t\"name\"\t\t\"" + name + "\"\n\t\"StateFlags\"\t\t\"" + state + "\"\n}");
            game(620, "Portal 2", 4); game(380, "Half-Life 2: Episode One", 68); game(1, "Stahuje se", 1026); game(228980, "Steamworks Common Redistributables", 4);
            File.WriteAllText(Path.Combine(own, "a.item"), "{\"DisplayName\":\"Hra\",\"AppName\":\"App\",\"CatalogNamespace\":\"ns\",\"CatalogItemId\":\"id\",\"AppCategories\":[\"public\",\"games\"]}"); File.WriteAllText(Path.Combine(own, "b.item"), "{\"DisplayName\":\"Unreal Engine\",\"AppCategories\":[\"engines\"]}");
            Is(string.Join("|", Games.Steam(own).Select(g => g.Name + "=" + g.Target).OrderBy(x => x)) == "Half-Life 2: Episode One=steam://rungameid/380|Portal 2=steam://rungameid/620" && Games.Steam("").Count == 0, "installed Steam games are found, unfinished downloads and Steam's own parts left out");
            Is(Games.Epic(own).Single().Target == "com.epicgames.launcher://apps/ns%3Aid%3AApp?action=launch&silent=true" && Games.Epic(own + "x").Count == 0, "installed Epic games are found");
            Is(Settings.Load(f) == null && File.ReadAllText(f + ".poskozeno") == "{ poškozené", "damaged settings are kept aside");
            for (int day = 1; day <= 12; day++) { s.Bright = 20 + day; s.Backup(f, new DateTime(2026, 1, day)); }
            Is(Settings.Backups(f).Count == 10 && Settings.Backups(f)[0].Key.Day == 12 && Settings.Backups(f)[9].Key.Day == 3, "the ten newest backups stay");
            Is(Settings.Load(f).Bright == 32 && Settings.Load(f).Rescued == "12. 1. 2026", "damaged settings come back from the newest backup");
            File.WriteAllText(Settings.Backups(f)[0].Value, ""); File.Delete(f); Is(Settings.Load(f).Bright == 31, "a damaged backup is skipped, a missing file is replaced too");
            Is(Settings.Parse("{\"Profiles\":[{\"Color\":99,\"Keys\":[null]}]}").Current.Lights(k => null).Length == 6, "incomplete settings are repaired");
        }
        finally { Directory.Delete(own, true); }

        string d = Path.Combine(Path.GetTempPath(), "keymigo-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(d);
        try
        {
            Func<string, string, Btn> drop = (n, text) => { File.WriteAllText(Path.Combine(d, n), text); return Drop.FromFile(Path.Combine(d, n)); };
            Btn web = drop("Seznam – zástupce.url", "[InternetShortcut]\r\nURL=https://seznam.cz/"), game = drop("Hra.url", "[InternetShortcut]\r\nURL=steam://rungameid/1"), folder = Drop.FromFile(d), program = drop("x.exe", "");
            Directory.CreateDirectory(Path.Combine(d, "zvuky")); File.WriteAllText(Path.Combine(d, "zvuky", "smich.mp3"), "ze starsi verze"); Sounds.Unpack(Path.Combine(d, "zvuky")); var ours = Sounds.Ours.Select(o => Sounds.Read(Path.Combine(d, "zvuky", o[0] + ".mp3"))).ToList();
            Is(ours.Count == 6 && ours.All(c => c.Data.Length > c.Rate * c.Channels / 2 && c.Data.Length < 7 * c.Rate * c.Channels && c.Data.Max(v => (int)v) > 9000), "all six sounds that come with the app can be played");
            string theirs = Path.Combine(d, "zvuky", "moje.mp3"); File.WriteAllText(theirs, ""); Sounds.Remove(Path.Combine(d, "zvuky")); bool kept = Directory.GetFiles(Path.Combine(d, "zvuky")).Length == 1; File.Delete(theirs); Sounds.Remove(Path.Combine(d, "zvuky"));
            Is(kept && !Directory.Exists(Path.Combine(d, "zvuky")), "taking our sounds away leaves the user's own");
            string tone = Path.Combine(d, "fanfara.wav"); using (var o = new BinaryWriter(File.Create(tone))) { o.Write(Encoding.ASCII.GetBytes("RIFF")); o.Write(36 + 44100); o.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); o.Write(16); o.Write((short)1); o.Write((short)1); o.Write(44100); o.Write(88200); o.Write((short)2); o.Write((short)16); o.Write(Encoding.ASCII.GetBytes("data")); o.Write(44100); for (int i = 0; i < 22050; i++) o.Write((short)(9000 * Math.Sin(i / 9.0))); }
            var clip = Sounds.Read(tone); Is(clip.Rate == 44100 && clip.Channels == 1 && Math.Abs(clip.Data.Length - 22050) < 500 && Drop.FromFile(tone).Type == "snd", "a sound file is read and dropping it makes a sound key");
            Is(web.Type == "web" && web.Target == "https://seznam.cz/" && web.Name == "Seznam", "a dropped web shortcut opens the web");
            Is(game.Type == "run" && game.Target.EndsWith("Hra.url"), "a dropped game shortcut stays a shortcut");
            Is(folder.Type == "dir" && folder.Target == d && program.Type == "run" && program.Name == "x", "a dropped folder and program are recognised");
            Is(Drop.Read(new System.Windows.DataObject("https://a.cz/x")).Target == "https://a.cz/x" && Drop.Read(new System.Windows.DataObject("jen text")) == null, "a dropped link works and plain text is refused");
        }
        finally { Directory.Delete(d, true); }

        // the sources lie next to the exe only while building
        string src = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "src"), czech = "ěščřžýáíéúůďťňóĚŠČŘŽÝÁÍÉÚŮĎŤŇÓ";
        if (Directory.Exists(src))
        {
            var texts = Directory.GetFiles(src, "*.xaml").SelectMany(x => Regex.Matches(File.ReadAllText(x), "\\b(?:Text|Content|ToolTip|AutomationProperties\\.Name|Title)=\"([^\"{][^\"]*)\"").Cast<Match>().Select(m => m.Groups[1].Value)).Where(x => !new[] { "KEYMIGO", "KEYMIG", "by Jakub Linart", "Ctrl + Z" }.Contains(x))
                .Concat(Directory.GetFiles(src, "*.cs").Where(x => !new[] { "Lang.cs", "SelfTest.cs" }.Contains(Path.GetFileName(x))).SelectMany(x => Regex.Matches(File.ReadAllText(x), "@\"(?:[^\"]|\"\")*\"|'(?:[^'\\\\]|\\\\.[0-9A-Fa-f]*)'|(\\bT\\()?\"((?:[^\"\\\\]|\\\\.)*)\"").Cast<Match>().Where(m => m.Groups[1].Success || m.Groups[2].Value.IndexOfAny(czech.ToCharArray()) >= 0).Select(m => Regex.Unescape(m.Groups[2].Value))));
            var lost = texts.Where(x => !x.Contains("(zástupce|") && !Lang.Knows(x) && !Lang.Knows(Regex.Replace(x, "\\|[^|]*$", ""))).Distinct().ToList();
            Is(texts.Count() > 250 && lost.Count == 0, "every one of " + texts.Count() + " texts has its English" + string.Concat(lost.Select(x => "\n       " + x)));
        }
        var turned = Settings.Parse("{\"Nap\":true,\"English\":false,\"Bright\":50,\"Profiles\":[{\"Name\":\"A\",\"Id\":\"x\",\"Keys\":[{\"Name\":\"B\",\"Type\":\"mic\"}]}]}"); string once = turned.Json(); GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
        Is(Settings.Parse(once).Json() == once && once.IndexOf("Profiles") < once.IndexOf("Nap"), "the same settings are always written the same way");
        Lang.English = true;
        Is(Lang.T("Mikrofon") == "Microphone" && Lang.T("Moje klávesa") == "Moje klávesa" && Lang.Keys("Ctrl + Mezerník") == "Ctrl + Space" && Settings.Day(new DateTime(2026, 1, 12)) == "12 January 2026" && Known.For("File Explorer").Any(), "in English the ready-made names are translated and the user's own stay");
        Lang.English = false; Is(Lang.T("Mikrofon") == "Mikrofon" && !Settings.Parse("{\"Profiles\":[{}]}").English, "who has Czech keeps it");

        Console.WriteLine(bad == 0 ? "ALL OK" : bad + " FAILED"); return bad;
    }
}
