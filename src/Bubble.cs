using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

// A window over other programs: the short message at the bottom, or the cheat sheet in the middle. It never takes the focus and clicks go through it.
public class Bubble
{
    const double Wide = 320, Tall = 76;
    readonly Window w = new Window
    {
        WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true,
        Background = Brushes.Transparent, Topmost = true, ShowActivated = false, ShowInTaskbar = false, IsHitTestVisible = false, FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI")
    };
    readonly DispatcherTimer hide = new DispatcherTimer(); readonly bool middle;

    public Bubble(string title, bool middle = false)
    {
        w.Title = title; this.middle = middle; hide.Tick += delegate { Hide(); };
        IntPtr h = new WindowInteropHelper(w).EnsureHandle();
        SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x20 | 0x80 | 0x08000000); // click-through, not in Alt+Tab, never active
    }

    public bool Visible { get { return w.IsVisible; } }
    public void Hide() { hide.Stop(); w.Hide(); }

    // level: 0 to 1 draws a bar, below 0 none
    public void Show(string icon, string title, string value, double level, string color, TimeSpan time)
    {
        var line = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        var pic = Deck.Icon(icon, 24); pic.Margin = new Thickness(0, 0, 12, 0); line.Children.Add(pic);
        var right = new TextBlock { Text = value, FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = Deck.Paint(color), VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(right, Dock.Right); line.Children.Add(right);
        line.Children.Add(new TextBlock { Text = title, FontSize = 16, VerticalAlignment = VerticalAlignment.Center });
        var all = new DockPanel();
        if (level >= 0)
        {
            var bar = new Grid { Height = 6, Margin = new Thickness(0, 8, 0, 0) }; DockPanel.SetDock(bar, Dock.Bottom); all.Children.Add(bar);
            bar.Children.Add(new Border { Background = Deck.Paint("#303745"), CornerRadius = new CornerRadius(3) });
            bar.Children.Add(new Border { Background = Deck.Paint(color), CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left, Width = level * (Wide - 38) });
        }
        all.Children.Add(line); Fill(all); Show(Wide, Tall, time);
    }

    public void Fill(FrameworkElement all)
    {
        TextElement.SetForeground(all, Brushes.White);
        w.Content = new Border { Background = Deck.Paint("#12161D", 0.96), BorderBrush = Deck.Paint("#3F4A5F"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(18, 10, 18, 12), Child = all };
    }

    public void Show(double wide, double tall, TimeSpan time)
    {
        w.Width = wide; w.Height = tall;
        if (!w.IsVisible)
        {
            // the monitor with the active window, turned from pixels into WPF units
            var area = Forms.Screen.FromHandle(GetForegroundWindow()).WorkingArea; double unit = SystemParameters.PrimaryScreenHeight / Forms.Screen.PrimaryScreen.Bounds.Height;
            w.Left = (area.Left + area.Width / 2.0) * unit - wide / 2; w.Top = middle ? (area.Top + area.Height / 2.0) * unit - tall / 2 : area.Bottom * unit - tall - 40;
            w.Show(); w.Topmost = false; w.Topmost = true; // back above other windows that stay on top
        }
        hide.Stop(); hide.Interval = time; hide.Start();
    }

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int what);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int what, int value);
}
