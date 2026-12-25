using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using F = System.Windows.Forms;

namespace Hayen
{
    /// <summary>The icon next to the clock while Hayen stays in the background. Left click opens the window, right click a small menu.</summary>
    public class Tray : IDisposable
    {
        readonly F.NotifyIcon icon; readonly System.Drawing.Icon picture; readonly Action open, quit; Window menu; string line = "";
        public Tray(Action open, Action quit)
        {
            this.open = open; this.quit = quit; using (var s = Res.Open("Hayen.ico")) picture = new System.Drawing.Icon(s, F.SystemInformation.SmallIconSize);
            icon = new F.NotifyIcon { Icon = picture, Text = "Hayen", Visible = true };
            icon.MouseClick += (s, e) => { if (e.Button == F.MouseButtons.Left) { Shut(); open(); } else if (e.Button == F.MouseButtons.Right) Menu(); };
        }
        /// <summary>The battery shown when pointing at the icon, or an empty text.</summary>
        public void Tell(string battery) { line = battery; string t = battery == "" ? "Hayen" : "Hayen · " + battery; if (t.Length > 63) t = t.Substring(0, 62) + "…"; if (icon.Text != t) icon.Text = t; } // Windows takes 63 characters

        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr z, int x, int y, int w, int t, int f);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        void Shut() { var m = menu; menu = null; if (m != null) m.Close(); }
        Tap Choice(string name, string glyph, Action act)
        {
            var t = new Row(name, glyph); t.Click += (s, e) => { Shut(); act(); }; return t;
        }
        class Row : Tap
        {
            readonly Border lit = new Border { CornerRadius = new CornerRadius(10), Background = Ui.W(.12), Opacity = 0 };
            public Row(string name, string glyph) : base(10)
            {
                Height = 40; PressScale = .98; AutomationProperties.SetName(this, L.T(name)); var i = Ui.Icon(glyph, 15, .85); i.Width = 20; Body.Add(lit, Ui.Row(i, Ui.Text(name, 14, 1).At(11)).At(12, 0, 18));
                IsKeyboardFocusedChanged += (s, e) => Light(); MouseEnter += (s, e) => Light(); MouseLeave += (s, e) => Light();
            }
            void Light() { Motion.To(lit, UIElement.OpacityProperty, IsMouseOver || IsKeyboardFocused ? 1 : 0, .15); }
        }
        void Menu()
        {
            Shut(); var at = F.Cursor.Position; var area = F.Screen.FromPoint(at).WorkingArea; Tap first = Choice("Hayen 열기", "\uE8A7", open); var all = new StackPanel { MinWidth = 190 };
            if (line != "") all.Children.Add(Ui.Text(line, 12.5, .7).At(14, 6, 14, 8)); all.Add(first, Choice("종료", "\uE7E8", quit));
            var plate = new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(6), Margin = new Thickness(10), Background = Ui.S(Theme.Light ? Color.FromRgb(248, 248, 250) : Color.FromRgb(24, 24, 26)), BorderBrush = Ui.W(.18), BorderThickness = new Thickness(1), Child = all };
            var m = new Window { Title = "Hayen", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true, SizeToContent = SizeToContent.WidthAndHeight, FontFamily = Ui.Face(), Content = plate, Left = -9999, Top = -9999, Opacity = 0 }; menu = m;
            m.Deactivated += (s, e) => { if (menu == m) Shut(); }; m.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) Shut(); else if (e.Key == Key.Down || e.Key == Key.Up) { m.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)); e.Handled = true; } };
            m.Show(); var h = new WindowInteropHelper(m).Handle;
            for (int i = 0; i < 2; i++) // the second time with the size it has at that screen's scale
            {
                var to = PresentationSource.FromVisual(m).CompositionTarget.TransformToDevice; int w = (int)Math.Ceiling(m.ActualWidth * to.M11), t = (int)Math.Ceiling(m.ActualHeight * to.M22);
                SetWindowPos(h, IntPtr.Zero, Math.Max(area.Left, Math.Min(at.X - w / 2, area.Right - w)), Math.Max(area.Top, Math.Min(at.Y - t, area.Bottom - t)), 0, 0, 0x15); m.UpdateLayout();
            }
            m.Opacity = 1; SetForegroundWindow(h); m.Activate(); first.Focus();
        }
        public void Dispose() { Shut(); icon.Visible = false; icon.Dispose(); picture.Dispose(); }
    }

    /// <summary>One Hayen at a time: starting it again brings the one already running to the front instead.</summary>
    public static class Door
    {
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);
        static EventWaitHandle bell; static RegisteredWaitHandle wait;
        /// <summary>False when another one is running. It is asked to show itself, unless this start was a quiet one.</summary>
        public static bool Enter(string name, bool quiet)
        {
            bool fresh; try { bell = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\" + name, out fresh); } catch (Exception) { return true; }
            if (!fresh) { if (!quiet) { AllowSetForegroundWindow(-1); bell.Set(); } bell.Dispose(); bell = null; } return fresh;
        }
        public static void Heard(Action ring) { if (bell != null) wait = ThreadPool.RegisterWaitForSingleObject(bell, (s, late) => ring(), null, -1, false); }
        /// <summary>Lets the next one in, before this one is gone.</summary>
        public static void Leave() { if (wait != null) wait.Unregister(null); wait = null; if (bell != null) bell.Dispose(); bell = null; }
    }
}
