using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32.SafeHandles;

// What the pad looked like before the app took over; put back on exit.
public class PadBackup { public int Profile; public byte[] Light; public byte[] Rgb; }

// HCY-K006, electronics 36ae:246f (k6_n1). The app lives in the pad's own profile 6,
// so profiles 1-5 stay as they came. Lights are shared by all profiles of the pad.
public class Pad
{
    const int OwnProfile = 5, CustomLight = 12, RgbBytes = 30;
    public static readonly int[] KeyIndex = { 0, 1, 2, 7, 8, 9 };
    // pad input -> key it sends: 6 keys F13-F18, knob up F19, knob down F20, knob press F21
    static readonly int[][] Map = {
        new[]{0,0x68}, new[]{1,0x69}, new[]{2,0x6A}, new[]{7,0x6B}, new[]{8,0x6C}, new[]{9,0x6D},
        new[]{5,0x6E}, new[]{6,0x6F}, new[]{4,0x70} };

    public volatile string Status = "hledám";
    public volatile bool Connected;
    public event Action Changed;

    readonly AutoResetEvent wake = new AutoResetEvent(false);
    readonly Thread thread;
    readonly string backupFile; // exists only while the app holds the pad, so a crash loses nothing
    PadBackup backup;
    volatile int[] wanted;
    volatile bool stop, reconnect;
    Device dev;

    public Pad(string backupFile) { this.backupFile = backupFile; thread = new Thread(Loop); thread.IsBackground = true; }
    public void Start() { thread.Start(); }
    // six colours, or three numbers: the pad's own effect, its brightness 1 to 4 and speed 0 to 4
    public void Show(int[] colors) { wanted = colors; wake.Set(); }
    public void Reconnect() { reconnect = true; wake.Set(); }
    public void Stop() { stop = true; wake.Set(); thread.Join(3000); }

    public static byte[] KeyFrame(int index, int usage) { return new byte[] { 16, 7, (byte)(index * 4), 0, 0, 0, 0, 32, 0, (byte)usage, 0 }; }
    public static byte[] ColorFrame(int index, int rgb) { return new byte[] { 20, 3, (byte)(index * 3), 0, 0, 0, 0, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb }; }
    static readonly byte[] OwnLight = { 1, 0, CustomLight, 4, 2, 0, 0, 0, 0, 0, 255 };
    // what the pad can play by itself, in the order offered; 0 = the colours of the keys
    public static readonly Dictionary<int, string> Effects = new Dictionary<int, string> { {0,"Barvy tlačítek"}, {4,"Vlna"}, {5,"Vlna nahoru a dolů"}, {3,"Duha"}, {2,"Dýchání"},
        {8,"Hvězdy"}, {6,"Déšť"}, {7,"Meteor"}, {9,"Kruhy po stisku"}, {10,"Kruhy ve tmě"}, {11,"Jen zmáčknuté"} };
    // the pad's own defaults; the seventh byte 0 = all colours, 1 = a single one
    public static byte[] EffectLight(int[] e) { return new byte[] { 1, 0, (byte)e[0], (byte)e[1], (byte)e[2], (byte)(e[0] == 4 ? 1 : 3), 0, 8, 255, 255, 255 }; }
    static byte[] LightFrame(byte[] block) { return new byte[] { 11, 11, 0, 0 }.Concat(block).ToArray(); }

    void Loop()
    {
        int[] shown = null; bool foreign = false;
        while (!stop)
        {
            try
            {
                if (reconnect) { reconnect = false; foreign = false; Close(); }
                if (dev == null)
                {
                    dev = Device.Open();
                    if (dev == null) { Report(false, Lang.T("nepřipojeno")); wake.WaitOne(2000); continue; }
                    TakeOver(); shown = null; Report(true, Lang.T("připojeno"));
                }
                // another program (the maker's web page) switched the pad: leave it alone until asked
                if (!foreign && ActiveProfile() != OwnProfile) { foreign = true; Report(false, Lang.T("přepnuto jiným programem")); }
                if (!foreign)
                {
                    int[] want = wanted; bool effect = want != null && want.Length == 3;
                    if (effect && (shown == null || !shown.SequenceEqual(want))) dev.Ask(LightFrame(EffectLight(want)));
                    if (want != null && !effect && shown != null && shown.Length == 3) { dev.Ask(LightFrame(OwnLight)); shown = null; }
                    for (int i = 0; want != null && !effect && i < 6; i++)
                        if (shown == null || shown[i] != want[i]) dev.Ask(ColorFrame(KeyIndex[i], want[i]));
                    if (want != null) shown = (int[])want.Clone();
                }
            }
            catch (Exception e) { Close(); Report(false, Lang.T("neodpovídá (") + e.Message + ")"); wake.WaitOne(1000); continue; }
            wake.WaitOne(2000);
        }
        try { if (dev != null && !foreign) GiveBack(); } catch (Exception) { } // unplugged during exit: nothing to give back
        Close();
    }

    int ActiveProfile() { return dev.Ask(5)[16]; }

    void TakeOver()
    {
        int active = ActiveProfile(); byte[] light = dev.Ask(10).Skip(5).Take(11).ToArray();
        backup = StillOurs(active, light) ? LoadBackup(backupFile) : null; // after a crash, or after another program changed only the profile: the file holds the true state
        if (backup == null)
        {
            backup = new PadBackup { Profile = active, Light = light, Rgb = dev.Ask(19, 58, 0, 0).Skip(8).Take(RgbBytes).ToArray() };
            File.WriteAllText(backupFile, new JavaScriptSerializer().Serialize(backup));
        }
        dev.Ask(251, OwnProfile);
        if (ActiveProfile() != OwnProfile) throw new IOException(Lang.T("nepřepnula profil"));
        byte[] keys = ReadKeys();
        foreach (int[] m in Map.Where(m => !KeyIs(keys, m))) dev.Ask(KeyFrame(m[0], m[1]));
        keys = ReadKeys();
        if (!Map.All(m => KeyIs(keys, m))) throw new IOException(Lang.T("neuložila tlačítka"));
        dev.Ask(LightFrame(OwnLight));
    }

    // all profiles of the pad share one light, so our light means the original was not given back yet
    public static bool StillOurs(int profile, byte[] light) { return profile == OwnProfile || light[2] == CustomLight; }
    public static PadBackup LoadBackup(string file)
    {
        if (!File.Exists(file)) return null;
        try { var b = new JavaScriptSerializer().Deserialize<PadBackup>(File.ReadAllText(file)); return b != null && b.Light != null && b.Light.Length == 11 && b.Rgb != null && b.Rgb.Length == RgbBytes ? b : null; }
        catch (Exception) { return null; } // half-written file: read the pad again
    }

    byte[] ReadKeys() { return dev.Ask(8, 58, 0, 0, 0, 0).Skip(8).ToArray(); }
    static bool KeyIs(byte[] t, int[] m) { int o = m[0] * 4; return t[o] == 32 && t[o + 1] == 0 && t[o + 2] == m[1]; }

    void GiveBack()
    {
        for (int i = 0; i < RgbBytes / 3; i++)
            dev.Ask(ColorFrame(i, backup.Rgb[3 * i] << 16 | backup.Rgb[3 * i + 1] << 8 | backup.Rgb[3 * i + 2]));
        dev.Ask(LightFrame(backup.Light));
        dev.Ask(251, (byte)(backup.Profile == OwnProfile ? 0 : backup.Profile));
        File.Delete(backupFile);
    }

    void Close() { if (dev != null) { dev.Dispose(); dev = null; } }
    void Report(bool ok, string text)
    {
        if (Connected == ok && Status == text) return;
        Connected = ok; Status = text; var c = Changed; if (c != null) c();
    }

    // One 64-byte report out, one 64-byte answer back (AA, command, ...).
    class Device : IDisposable
    {
        readonly FileStream fs;
        readonly BlockingCollection<byte[]> inbox = new BlockingCollection<byte[]>();

        Device(SafeFileHandle h)
        {
            fs = new FileStream(h, FileAccess.ReadWrite, 65, true);
            var t = new Thread(Read); t.IsBackground = true; t.Start();
        }

        void Read()
        {
            try { while (true) { var r = new byte[65]; if (fs.Read(r, 0, 65) <= 0) break; inbox.Add(r.Skip(1).ToArray()); } }
            catch (Exception) { } // unplugged or closed; Ask reports it
            inbox.CompleteAdding();
        }

        public byte[] Ask(params byte[] command)
        {
            byte[] old, f; while (inbox.TryTake(out old)) { }
            var w = new byte[65]; w[1] = 6; Array.Copy(command, 0, w, 2, command.Length);
            fs.Write(w, 0, 65); fs.Flush();
            int until = Environment.TickCount + 1000, left;
            // this pad answers a key-table read (8) as 7; frames for other programs are skipped
            byte reply = command[0] == 8 ? (byte)7 : command[0];
            while ((left = until - Environment.TickCount) > 0 && inbox.TryTake(out f, left))
                if (f[0] == 0xAA && f[1] == reply) return f;
            throw new IOException(Lang.T("bez odpovědi"));
        }

        public void Dispose() { fs.Dispose(); }

        public static Device Open()
        {
            Guid g; HidD_GetHidGuid(out g);
            IntPtr set = SetupDiGetClassDevsW(ref g, null, IntPtr.Zero, 0x12); // present device interfaces
            try
            {
                var x = new Interface(); x.Size = Marshal.SizeOf(typeof(Interface));
                for (uint i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref x); i++)
                {
                    uint need; SetupDiGetDeviceInterfaceDetailW(set, ref x, IntPtr.Zero, 0, out need, IntPtr.Zero);
                    IntPtr b = Marshal.AllocHGlobal((int)need); string path = null;
                    try
                    {
                        Marshal.WriteInt32(b, 8);
                        if (SetupDiGetDeviceInterfaceDetailW(set, ref x, b, need, out need, IntPtr.Zero)) path = Marshal.PtrToStringUni(b + 4);
                    }
                    finally { Marshal.FreeHGlobal(b); }
                    if (path == null || path.IndexOf("vid_36ae&pid_246f&mi_02", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    var h = CreateFileW(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
                    if (!h.IsInvalid) return new Device(h);
                }
                return null;
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
        }

        [StructLayout(LayoutKind.Sequential)] struct Interface { public int Size; public Guid Class; public int Flags; public IntPtr Reserved; }
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevsW(ref Guid g, string e, IntPtr w, uint flags);
        [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr dev, ref Guid g, uint i, ref Interface x);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr set, ref Interface x, IntPtr detail, uint size, out uint need, IntPtr info);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFileW(string p, uint access, uint share, IntPtr sa, uint mode, uint flags, IntPtr t);
    }
}
