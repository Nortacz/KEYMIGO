using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

// One exe is both the app and its installer: under a name with "Setup" it installs, otherwise it runs.
public static class Setup
{
    const string Uninstaller = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\KEYMIGO", Startup = @"Software\Microsoft\Windows\CurrentVersion\Run",
        Switched = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"; // where Task Manager keeps what the user turned off
    static readonly string Me = Assembly.GetExecutingAssembly().Location;
    public static readonly Version Mine = Assembly.GetExecutingAssembly().GetName().Version;
    public static bool IsInstaller { get { return Path.GetFileName(Me).IndexOf("setup", StringComparison.OrdinalIgnoreCase) >= 0; } }

    static string Saved(string key, string name) { using (var k = Registry.CurrentUser.OpenSubKey(key)) return k == null ? null : k.GetValue(name) as string; }
    public static string Installed { get { return Saved(Uninstaller, "InstallLocation"); } }
    static string Desktop { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "KEYMIGO.lnk"); } }
    static string Menu { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "KEYMIGO.lnk"); } }
    static bool Same(string a, string b) { return a != null && b != null && Path.GetFullPath(a).TrimEnd('\\').Equals(Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }

    // ---- starting with Windows ----
    public static bool StartsWithWindows
    {
        get { using (var k = Registry.CurrentUser.OpenSubKey(Switched)) { var off = k == null ? null : k.GetValue("KEYMIGO") as byte[]; return Saved(Startup, "KEYMIGO") != null && (off == null || off.Length == 0 || off[0] % 2 == 0); } }
        set { SetStartup(Me, value); }
    }
    static void SetStartup(string exe, bool on)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(Startup)) if (on) k.SetValue("KEYMIGO", "\"" + exe + "\" --tray"); else k.DeleteValue("KEYMIGO", false);
        using (var k = Registry.CurrentUser.CreateSubKey(Switched)) k.DeleteValue("KEYMIGO", false);
    }

    // ---- updates ----
    // new versions are looked for in the folder this one was installed from
    public static string Show(Version v) { return v.ToString(v.Revision > 0 ? 4 : 3); } // the fourth number only for trial versions
    public static string Source
    {
        get { string here = Path.GetDirectoryName(Me); return Path.Combine(Same(Installed, here) ? Saved(Uninstaller, "InstallSource") ?? here : Path.Combine(here, "instalacka"), "KEYMIGO-Setup.exe"); }
    }
    // null = no KEYMIGO there
    public static Version VersionOf(string exe)
    {
        if (!File.Exists(exe)) return null;
        var i = FileVersionInfo.GetVersionInfo(exe); return i.ProductName == "KEYMIGO" ? new Version(i.FileMajorPart, i.FileMinorPart, i.FileBuildPart, i.FilePrivatePart) : null;
    }

    // GitHub has them too; its address "latest" leads to the newest release, which has the version at the end
    const string Releases = "https://github.com/Nortacz/KEYMIGO/releases";
    static readonly string Fetched = Path.Combine(Path.GetTempPath(), @"KEYMIGO-aktualizace\KEYMIGO-Setup.exe");
    static HttpWebRequest Ask(string url)
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; // GitHub takes nothing older
        var q = (HttpWebRequest)WebRequest.Create(url); q.UserAgent = "KEYMIGO"; q.Timeout = q.ReadWriteTimeout = 15000; return q;
    }
    // null = the address does not end with a version
    public static Version Tag(string url) { Version v; string start = Releases + "/tag/v"; return url != null && url.StartsWith(start) && Version.TryParse(url.Substring(start.Length) + ".0", out v) ? v : null; }
    public static Version OnGitHub()
    {
        try { Directory.Delete(Path.GetDirectoryName(Fetched), true); } catch (Exception) { } // left by the last update
        var q = Ask(Releases + "/latest"); q.Method = "HEAD"; q.AllowAutoRedirect = false; using (var a = q.GetResponse()) return Tag(a.Headers["Location"]);
    }
    // it will be run, so only a whole KEYMIGO of just this version is accepted
    public static string Fetch(Version v)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Fetched)); long whole;
        using (var a = Ask(Releases + "/download/v" + v.ToString(3) + "/KEYMIGO-Setup.exe").GetResponse()) using (var from = a.GetResponseStream()) using (var to = File.Create(Fetched)) { whole = a.ContentLength; from.CopyTo(to); }
        if (new FileInfo(Fetched).Length != whole || VersionOf(Fetched) != v) { File.Delete(Fetched); throw new IOException(Lang.T("soubor z GitHubu není celý, zkus to znovu.")); }
        return Fetched;
    }
    public static int Update()
    {
        try { Install(Installed ?? Default, StartsWithWindows, File.Exists(Desktop)); Start("--updated"); return 0; }
        catch (Exception e) { MessageBox.Show(Lang.T("Aktualizace se nepovedla: ") + e.Message, "KEYMIGO", MessageBoxButton.OK, MessageBoxImage.Error); return 1; }
    }

    // ---- installing ----
    public static string Default { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "KEYMIGO"); } }
    // Program Files: only an administrator may write there
    static bool Guarded(string dir) { return new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }.Any(p => Path.GetFullPath(dir).StartsWith(Environment.GetFolderPath(p) + "\\", StringComparison.OrdinalIgnoreCase)); }
    // where the app in this folder keeps its settings and backups; the sounds are always next to the program
    public static string Data(string dir) { return Guarded(dir) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KEYMIGO") : dir; }
    static void Start(string args) { Process.Start(new ProcessStartInfo(Path.Combine(Installed, "KEYMIGO.exe"), args) { UseShellExecute = true, WorkingDirectory = Installed }); }

    static void Install(string dir, bool startup, bool desktop)
    {
        dir = Path.GetFullPath(dir); string from = Path.GetDirectoryName(Me), exe = Path.Combine(dir, "KEYMIGO.exe"), data = Data(dir); bool guarded = Guarded(dir);
        if (!guarded) Bring(dir); // fails here, before anything is closed or replaced
        string running = CloseRunning();
        try { if (guarded) Elevated("--copy \"" + dir.TrimEnd('\\') + "\""); else Swap(dir); }
        catch (Exception) { if (running != null) Process.Start(Path.Combine(running, "KEYMIGO.exe"), "--tray"); throw; } // refused: the old one goes on
        Directory.CreateDirectory(data);
        // the user's keys come along from the copy that was running, or from the one lying next to the installer
        foreach (string name in new[] { "nastaveni.json", "klavesnicka-puvodni.json" })
        {
            string to = Path.Combine(data, name), old = new[] { running, from, Path.GetDirectoryName(from) }.Where(d => d != null).Select(d => Path.Combine(Data(d), name)).FirstOrDefault(File.Exists);
            if (old != null && !File.Exists(to)) File.Copy(old, to);
        }
        Shortcut(Menu, exe); if (desktop) Shortcut(Desktop, exe); else File.Delete(Desktop);
        SetStartup(exe, startup);
        using (var k = Registry.CurrentUser.CreateSubKey(Uninstaller))
        {
            k.SetValue("DisplayName", "KEYMIGO"); k.SetValue("DisplayVersion", Mine.ToString(3)); k.SetValue("Publisher", "Jakub Linart"); k.SetValue("DisplayIcon", exe);
            k.SetValue("InstallLocation", dir); k.SetValue("InstallSource", Same(from, Path.GetDirectoryName(Fetched)) ? Saved(Uninstaller, "InstallSource") ?? from : from); k.SetValue("UninstallString", "\"" + exe + "\" --uninstall");
            k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1); k.SetValue("EstimatedSize", (int)(new FileInfo(exe).Length / 1024));
        }
    }

    static void Bring(string dir) { Directory.CreateDirectory(dir); File.Copy(Me, Path.Combine(dir, "KEYMIGO.exe.new"), true); }
    static void Swap(string dir) { string exe = Path.Combine(dir, "KEYMIGO.exe"); File.Delete(exe); File.Move(exe + ".new", exe); }

    // only copying and deleting in Program Files runs as administrator; settings, shortcuts and the app itself stay with the user
    static void Elevated(string args)
    {
        try { using (var p = Process.Start(new ProcessStartInfo(Me, args) { Verb = "runas", UseShellExecute = true })) { p.WaitForExit(); if (p.ExitCode != 0) throw new IOException(Lang.T("Do Program Files se nepodařilo zapsat.")); } }
        catch (Win32Exception e) { if (e.NativeErrorCode != 1223) throw; throw new IOException(Lang.T("Bez povolení od Windows to do Program Files nejde. Zkus to znovu a klikni na Ano.")); }
    }
    public static int Copy(string dir) { try { if (!Guarded(dir)) return 1; Bring(dir); Sounds.Unpack(Path.Combine(dir, "zvuky")); Swap(dir); return 0; } catch (Exception) { return 1; } }
    // a running exe cannot delete itself; the folder goes only when nothing is left in it
    public static int Remove()
    {
        Sounds.Remove(Path.Combine(Path.GetDirectoryName(Me), "zvuky"));
        Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & del \"" + Me + "\" & rmdir \"" + Path.GetDirectoryName(Me) + "\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        return 0;
    }

    // the app saves its settings and gives the pad back before it ends; returns its folder
    static string CloseRunning()
    {
        string dir = null; int me = Process.GetCurrentProcess().Id; var all = Process.GetProcessesByName("KEYMIGO").Where(p => p.Id != me).ToList();
        foreach (var p in all) try { dir = dir ?? Path.GetDirectoryName(p.MainModule.FileName); } catch (Exception) { } // already gone
        EventWaitHandle quit; if (EventWaitHandle.TryOpenExisting("Keymigo.quit", out quit)) quit.Set();
        if (all.Any(p => !p.WaitForExit(8000))) throw new IOException(Lang.T("KEYMIGO běží a nejde vypnout. Klikni na něj u hodin pravým tlačítkem, dej Ukončit a zkus to znovu."));
        return dir;
    }

    static void Shortcut(string file, string exe)
    {
        dynamic l = ((dynamic)Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"))).CreateShortcut(file);
        l.TargetPath = exe; l.WorkingDirectory = Path.GetDirectoryName(exe); l.Description = "KEYMIGO"; l.Save();
    }

    public static int Uninstall()
    {
        string dir = Path.GetDirectoryName(Me); if (!Same(Installed, dir)) return 1;
        if (MessageBox.Show(Lang.T("Odinstalovat KEYMIGO?\n\nNastavení tlačítek zůstane uložené v této složce, kdyby se ještě hodilo:\n") + Data(dir), "KEYMIGO", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return 0;
        try
        {
            CloseRunning(); if (Guarded(dir)) Elevated("--remove"); else Remove();
            File.Delete(Menu); File.Delete(Desktop);
            SetStartup(Me, false);
            Registry.CurrentUser.DeleteSubKeyTree(Uninstaller, false);
            return 0;
        }
        catch (Exception e) { MessageBox.Show(Lang.T("Odinstalování se nepovedlo: ") + e.Message, "KEYMIGO", MessageBoxButton.OK, MessageBoxImage.Error); return 1; }
    }

    public static int Run()
    {
        var w = (Window)Lang.Page("Setup.xaml"); w.Resources = ((Window)Lang.Page("Window.xaml")).Resources; // same look as the app
        Func<string, object> f = w.FindName; var folder = (TextBox)f("Folder"); var auto = (CheckBox)f("Startup"); var desk = (CheckBox)f("Desktop"); var go = (Button)f("Go"); var msg = (TextBlock)f("Msg");
        using (var x = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo2.ico")) { var sizes = BitmapDecoder.Create(x, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames; w.Icon = sizes[0]; ((Image)f("Logo")).Source = sizes.OrderBy(i => i.PixelWidth).Last(); }
        ((TextBlock)f("Version")).Text = Lang.T("Verze ") + Show(Mine);
        string dir = Installed; bool have = dir != null && File.Exists(Path.Combine(dir, "KEYMIGO.exe")); folder.Text = dir ?? Default;
        if (have)
        {
            Version old = VersionOf(Path.Combine(dir, "KEYMIGO.exe")); ((FrameworkElement)f("FolderWrap")).Visibility = Visibility.Collapsed; auto.IsChecked = StartsWithWindows; desk.IsChecked = File.Exists(Desktop);
            msg.Text = Lang.T("Teď máš verzi ") + (old == null ? "?" : Show(old)) + Lang.T(". Tlačítka, barvy a profily zůstanou."); go.Content = old != null && old < Mine ? Lang.T("Aktualizovat") : Lang.T("Nainstalovat znovu");
        }
        ((Button)f("Browse")).Click += delegate {
            using (var d = new Forms.FolderBrowserDialog { SelectedPath = folder.Text, Description = Lang.T("Kam KEYMIGO nainstalovat?") })
                if (d.ShowDialog() == Forms.DialogResult.OK) folder.Text = Path.GetFileName(d.SelectedPath.TrimEnd('\\')).Equals("KEYMIGO", StringComparison.OrdinalIgnoreCase) ? d.SelectedPath : Path.Combine(d.SelectedPath, "KEYMIGO");
        };
        go.Click += delegate {
            try
            {
                if (!Path.IsPathRooted(folder.Text.Trim())) throw new IOException(Lang.T("Vyber složku, kam se má KEYMIGO nainstalovat."));
                Install(folder.Text.Trim(), auto.IsChecked == true, desk.IsChecked == true); Start(have ? "--updated" : ""); w.Close();
            }
            catch (UnauthorizedAccessException) { msg.Text = Lang.T("Do téhle složky nejde zapisovat. Vyber jinou."); }
            catch (Exception e) { msg.Text = Lang.T("Nepovedlo se to: ") + e.Message; }
        };
        return new Application().Run(w);
    }
}
