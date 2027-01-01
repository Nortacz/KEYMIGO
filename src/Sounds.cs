using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

// Plays a sound file to the user and, through Sonar's virtual microphone, to everybody who hears the user's voice.
public class Sounds
{
    public class Clip { public short[] Data; public int Rate, Channels; }
    static readonly string[] Types = { ".mp3", ".wav", ".m4a", ".aac", ".wma", ".flac" };
    public static bool Knows(string file) { return Types.Contains(Path.GetExtension(file).ToLowerInvariant()); }
    public static string Filter { get { return Lang.T("Zvuky|") + string.Join(";", Types.Select(t => "*" + t)); } }

    // sounds that come with the app: resource, name; where they are from is written in src\zvuky\ZDROJE.txt
    public static readonly string[][] Ours = { new[]{"smich","Smích"}, new[]{"potlesk","Potlesk"}, new[]{"badumtsss","Badumtsss"}, new[]{"vireni","Víření bubnů"}, new[]{"pistala","Píšťala"}, new[]{"klakson","Klakson"} };
    // puts them next to the program as ordinary files; an update brings better ones, so a different file is replaced
    public static void Unpack(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var o in Ours) { string f = Path.Combine(folder, o[0] + ".mp3"); using (var from = Assembly.GetExecutingAssembly().GetManifestResourceStream(o[0] + ".mp3")) if (!File.Exists(f) || new FileInfo(f).Length != from.Length) using (var to = File.Create(f)) from.CopyTo(to); }
    }

    // takes away only our files, the folder goes when nothing else is in it
    public static void Remove(string folder)
    {
        if (!Directory.Exists(folder)) return;
        foreach (string f in Ours.Select(o => o[0]).Concat(new[] { "buceni" })) File.Delete(Path.Combine(folder, f + ".mp3")); // booing came with versions up to 1.8.1
        if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
    }

    const string Mic = "SteelSeries Sonar - Microphone";
    public volatile string Playing; // file, null = silence
    public event Action Changed;
    public event Action<string> Failed;
    int turn;

    // one sound at a time; the same key again stops it
    public void Play(string file)
    {
        int mine = Interlocked.Increment(ref turn); Playing = Playing == file ? null : file; Tell(Changed); if (Playing == null) return;
        ThreadPool.QueueUserWorkItem(delegate
        {
            var outs = new List<Out>();
            try
            {
                var clip = Read(file); Level(clip.Data);
                outs.Add(new Out(-1, clip)); int mic = Find(Mic); if (mic >= 0) outs.Add(new Out(mic, clip)); // -1 = what the user listens to
                foreach (var o in outs) o.Start();
                if (mic < 0) Fail(Lang.T("Zvuk slyšíš jen ty, mikrofon ze Sonaru nevidím."));
                while (Volatile.Read(ref turn) == mine && outs.Any(o => !o.Done)) Thread.Sleep(15);
            }
            catch (Exception) { Fail(Lang.T("Tenhle zvuk přehrát neumím: ") + Path.GetFileName(file)); }
            finally { foreach (var o in outs) o.Dispose(); if (Volatile.Read(ref turn) == mine) { Playing = null; Tell(Changed); } }
        });
    }
    public void Stop() { Interlocked.Increment(ref turn); }
    static void Tell(Action a) { if (a != null) a(); }
    void Fail(string why) { var f = Failed; if (f != null) f(why); }

    // files differ a lot in loudness, so each one goes to about the level of a voice and nobody gets a shock
    public static void Level(short[] d)
    {
        double sum = 0; int n = 0, top = 1; foreach (short v in d) { int a = Math.Abs((int)v); if (a > top) top = a; if (a > 300) { sum += (double)v * v; n++; } }
        if (n == 0) return; double by = Math.Min(3300 / Math.Sqrt(sum / n), 29000.0 / top); for (int i = 0; i < d.Length; i++) d[i] = (short)(d[i] * by);
    }

    // ---- file to samples, by the decoders that are part of Windows ----
    // shortcut: the whole file is read before it plays and only its first ten minutes, read it by pieces if somebody wants long music
    public static Clip Read(string file)
    {
        MFStartup(0x20070, 0); IReader r = null;
        try
        {
            MFCreateSourceReaderFromURL(file, IntPtr.Zero, out r); IType t; MFCreateMediaType(out t);
            Guid major = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), audio = new Guid("73647561-0000-0010-8000-00aa00389b71"), sub = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"), pcm = new Guid("00000001-0000-0010-8000-00aa00389b71"),
                 bits = new Guid("f2deb57f-40fa-4764-aa33-ed4f2d1ff669"), rate = new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba"), channels = new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a");
            t.SetGUID(ref major, ref audio); t.SetGUID(ref sub, ref pcm); t.SetUINT32(ref bits, 16); r.SetCurrentMediaType(First, IntPtr.Zero, t); r.GetCurrentMediaType(First, out t);
            var clip = new Clip(); t.GetUINT32(ref rate, out clip.Rate); t.GetUINT32(ref channels, out clip.Channels);
            using (var all = new MemoryStream())
            {
                for (long at = 0; at < 6000000000; )
                {
                    int stream, flags; ISample s; r.ReadSample(First, 0, out stream, out flags, out at, out s); if ((flags & 2) != 0) break; if (s == null) continue; // 2 = end of file
                    IBuffer b; s.ConvertToContiguousBuffer(out b); IntPtr p; int max, n; b.Lock(out p, out max, out n); var part = new byte[n]; Marshal.Copy(p, part, 0, n); b.Unlock(); all.Write(part, 0, n);
                    Marshal.ReleaseComObject(b); Marshal.ReleaseComObject(s);
                }
                clip.Data = new short[all.Length / 2]; Buffer.BlockCopy(all.ToArray(), 0, clip.Data, 0, clip.Data.Length * 2);
            }
            if (clip.Data.Length == 0) throw new InvalidDataException("silent"); return clip;
        }
        finally { if (r != null) Marshal.ReleaseComObject(r); MFShutdown(); }
    }
    const int First = unchecked((int)0xFFFFFFFD);

    [DllImport("mfplat.dll", PreserveSig = false)] static extern void MFStartup(int version, int flags);
    [DllImport("mfplat.dll")] static extern int MFShutdown();
    [DllImport("mfplat.dll", PreserveSig = false)] static extern void MFCreateMediaType(out IType t);
    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void MFCreateSourceReaderFromURL(string url, IntPtr options, out IReader r);

    [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IType
    {
        void a1(); void a2(); void a3(); void a4(); void GetUINT32(ref Guid key, out int value); void a6(); void a7(); void a8(); void a9(); void a10(); void a11(); void a12(); void a13(); void a14(); void a15(); void a16(); void a17(); void a18();
        void SetUINT32(ref Guid key, int value); void a20(); void a21(); void SetGUID(ref Guid key, ref Guid value);
    }
    [ComImport, Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IReader { void a1(); void a2(); void a3(); void GetCurrentMediaType(int stream, out IType t); void SetCurrentMediaType(int stream, IntPtr none, IType t); void a6(); void ReadSample(int stream, int control, out int actual, out int flags, out long time, out ISample s); }
    [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISample
    {
        void a1(); void a2(); void a3(); void a4(); void a5(); void a6(); void a7(); void a8(); void a9(); void a10(); void a11(); void a12(); void a13(); void a14(); void a15(); void a16(); void a17(); void a18(); void a19(); void a20();
        void a21(); void a22(); void a23(); void a24(); void a25(); void a26(); void a27(); void a28(); void a29(); void a30(); void b1(); void b2(); void b3(); void b4(); void b5(); void b6(); void b7(); void b8(); void ConvertToContiguousBuffer(out IBuffer b);
    }
    [ComImport, Guid("045fa593-8799-42b8-bc8d-8968c6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IBuffer { void Lock(out IntPtr data, out int max, out int length); void Unlock(); }

    // ---- samples to a sound device ----
    static int Find(string name)
    {
        for (int i = 0; i < waveOutGetNumDevs(); i++) { Caps c; if (waveOutGetDevCaps((IntPtr)i, out c, Marshal.SizeOf(typeof(Caps))) == 0 && c.Name.StartsWith(name)) return i; }
        return -1;
    }

    class Out : IDisposable
    {
        IntPtr device, header; GCHandle data; static readonly int size = Marshal.SizeOf(typeof(Header));
        public Out(int id, Clip c)
        {
            var f = new Format { Channels = (short)c.Channels, Rate = c.Rate, Block = (short)(2 * c.Channels), Bytes = 2 * c.Channels * c.Rate };
            int e = waveOutOpen(out device, id, f, IntPtr.Zero, IntPtr.Zero, 0); if (e != 0) throw new IOException("waveOut " + e);
            data = GCHandle.Alloc(c.Data, GCHandleType.Pinned); header = Marshal.AllocHGlobal(size); Marshal.StructureToPtr(new Header { Data = data.AddrOfPinnedObject(), Length = c.Data.Length * 2 }, header, false);
            waveOutPrepareHeader(device, header, size);
        }
        public void Start() { waveOutWrite(device, header, size); }
        public bool Done { get { return (((Header)Marshal.PtrToStructure(header, typeof(Header))).Flags & 1) != 0; } }
        public void Dispose() { waveOutReset(device); waveOutUnprepareHeader(device, header, size); waveOutClose(device); Marshal.FreeHGlobal(header); data.Free(); }
    }
    [StructLayout(LayoutKind.Sequential)] class Format { public short Tag = 1, Channels; public int Rate, Bytes; public short Block, Bits = 16, Extra; }
    [StructLayout(LayoutKind.Sequential)] struct Header { public IntPtr Data; public int Length, Recorded; public IntPtr User; public int Flags, Loops; public IntPtr Next, Reserved; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Caps { public short Maker, Product; public int Version; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; public int Formats; public short Channels, Reserved; public int Support; }
    [DllImport("winmm.dll")] static extern int waveOutGetNumDevs();
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int waveOutGetDevCaps(IntPtr id, out Caps c, int size);
    [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr device, int id, Format f, IntPtr callback, IntPtr user, int flags);
    [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr device, IntPtr header, int size);
    [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr device, IntPtr header, int size);
    [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr device, IntPtr header, int size);
    [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr device);
    [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr device);
}
