using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Things dragged from the desktop, Explorer or a browser, and the real icons of programs.
public static class Drop
{
    // null = nothing a key could open
    public static Btn Read(IDataObject d)
    {
        string text = d.GetDataPresent(DataFormats.UnicodeText) ? d.GetData(DataFormats.UnicodeText) as string : null;
        text = (text ?? "").Split('\n')[0].Trim(); if (IsWeb(text)) return new Btn { Type = "web", Target = text };
        var files = d.GetDataPresent(DataFormats.FileDrop) ? d.GetData(DataFormats.FileDrop) as string[] : null;
        return files == null || files.Length == 0 ? null : FromFile(files[0]);
    }

    public static Btn FromFile(string f)
    {
        string name = Regex.Replace(Path.GetFileNameWithoutExtension(f), " [–-] (zástupce|shortcut)$", "", RegexOptions.IgnoreCase), type = Path.GetExtension(f).ToLowerInvariant();
        if (Directory.Exists(f)) return new Btn { Type = "dir", Target = f, Name = Path.GetFileName(f.TrimEnd('\\')) };
        if (Sounds.Knows(f)) return new Btn { Type = "snd", Target = f, Name = name };
        if (type == ".url")
        {
            string to = File.ReadLines(f).Where(l => l.StartsWith("URL=", StringComparison.OrdinalIgnoreCase)).Select(l => l.Substring(4).Trim()).FirstOrDefault();
            if (IsWeb(to)) return new Btn { Type = "web", Target = to, Name = name }; // others, such as steam://, start through the shortcut itself
        }
        if (type == ".lnk")
        {
            dynamic l = ((dynamic)Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"))).CreateShortcut(f);
            string to = l.TargetPath, args = l.Arguments, dir = l.WorkingDirectory;
            if (Directory.Exists(to)) return new Btn { Type = "dir", Target = to, Name = name };
            // straight to the program where the shortcut adds nothing, so its icon can be deleted from the desktop
            if (File.Exists(to) && args == "" && (dir == "" || dir.TrimEnd('\\').Equals(Path.GetDirectoryName(to), StringComparison.OrdinalIgnoreCase)) && to.IndexOf(@"\Installer\", StringComparison.OrdinalIgnoreCase) < 0) f = to;
        }
        return new Btn { Type = "run", Target = f, Name = name };
    }

    static bool IsWeb(string t) { Uri u; return Uri.TryCreate(t, UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https"); }

    static readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>();
    // null = Windows has no icon for it
    public static ImageSource IconOf(string target)
    {
        ImageSource i; if (icons.TryGetValue(target, out i)) return i;
        IntPtr bits = IntPtr.Zero; string game = Games.Picture(target);
        try
        {
            if (game != null) { i = BitmapFrame.Create(new Uri(game), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); i.Freeze(); return icons[target] = i; }
            Guid id = typeof(IShellImage).GUID; bits = SHCreateItemFromParsingName(target, IntPtr.Zero, ref id).GetImage(new Size2 { W = 48, H = 48 }, 4);
            i = Imaging.CreateBitmapSourceFromHBitmap(bits, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); i.Freeze();
        }
        catch (Exception) { i = null; }
        finally { if (bits != IntPtr.Zero) DeleteObject(bits); }
        return icons[target] = i;
    }

    [StructLayout(LayoutKind.Sequential)] struct Size2 { public int W, H; }
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellImage { IntPtr GetImage(Size2 size, int flags); }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] [return: MarshalAs(UnmanagedType.Interface)]
    static extern IShellImage SHCreateItemFromParsingName(string path, IntPtr context, ref Guid id);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
}
