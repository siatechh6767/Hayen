using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Hayen
{
    public partial class MainWindow : Window
    {
        const double W = 1150, H = 724, Edge = 24, Corner = 30;
        const string CidooUrl = "https://cidootech.com/pages/downloads", NinjutsoUrl = "https://ninjutso.com/pages/download", ViaUrl = "https://usevia.app/", ForceUrl = "https://ninjaforce.ninjutso.cn/";

        readonly Core core; readonly bool demo; double fit = 1;
        readonly Grid host = new Grid(), stage = new Grid(), sheet = new Grid(); Grid layer, content, frosted, pages; readonly Grid shadow = new Grid(); readonly Border rim = new Border(); Image back;
        readonly RectangleGeometry clip = new RectangleGeometry();
        readonly Dictionary<string, FrameworkElement[]> parts = new Dictionary<string, FrameworkElement[]>(); readonly Dictionary<string, Grid> page = new Dictionary<string, Grid>();
        string here = ""; DispatcherTimer timer; bool closing, asking, leaving, ending, seen; Tray tray; int stowed; Logo logo; Pill refresh; Splash splash;

        public MainWindow(Core core, bool demo)
        {
            this.core = core; this.demo = demo;
            Title = "Hayen"; AutomationProperties.SetName(this, Title);
            Icon = System.Windows.Media.Imaging.BitmapFrame.Create(Res.Open("Hayen.ico"), System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            WindowStyle = WindowStyle.None; Background = Brushes.Transparent; ResizeMode = ResizeMode.CanResize;
            Foreground = Brushes.White; UseLayoutRounding = true; TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
            var area = SystemParameters.WorkArea; fit = Math.Min(1, Math.Min(area.Width / (W + 2 * Edge), area.Height / (H + 2 * Edge)));
            Width = MinWidth = (W + 2 * Edge) * fit; Height = MinHeight = (H + 2 * Edge) * fit; WindowStartupLocation = WindowStartupLocation.CenterScreen;

            host.LayoutTransform = new ScaleTransform(fit, fit); Content = host; Motion.Rig(host); host.Opacity = 0;
            for (int i = 1; i <= 11; i++) shadow.Children.Add(new Border { Background = Ui.S(Color.FromArgb(11, 0, 0, 0)), Margin = new Thickness(-i * 1.9, -i * 1.9 + 5, -i * 1.9, -i * 1.9 - (i < 10 ? 5 : 2)), CornerRadius = new CornerRadius(Corner + i * 1.9) }); shadow.IsHitTestVisible = false;
            stage.Clip = clip;
            stage.Add(sheet); sheet.Visibility = Visibility.Collapsed;
            rim.BorderThickness = new Thickness(1); rim.IsHitTestVisible = false;
            host.Add(shadow, stage, rim); Frame(false);
            stage.SizeChanged += (s, e) => { Shape(tile, 0); Cover(); };
            Backdrop.Init(stage);
            Build(); if (!Motion.Reduced && Bench.File == null) { splash = new Splash(); host.Children.Add(splash); KeyList(); tile = true; Veil(0, 0); }

            stage.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) { if (e.GetPosition(stage).Y < 80) Zoom(); return; } if (e.ButtonState == MouseButtonState.Pressed && WindowState == WindowState.Normal) try { DragMove(); } catch (InvalidOperationException) { } };
            stage.MouseMove += (s, e) => { if (asking) return; var p = e.GetPosition(stage); Backdrop.Look(p.X / stage.ActualWidth * 2 - 1, p.Y / stage.ActualHeight * 2 - 1); };
            stage.MouseLeave += (s, e) => Backdrop.Look(0, 0);
            stage.AllowDrop = true; Func<DragEventArgs, string> json = e => { var f = e.Data.GetData(DataFormats.FileDrop) as string[]; return f != null && f.Length == 1 && f[0].EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? f[0] : null; };
            stage.DragOver += (s, e) => { e.Effects = json(e) != null && !asking ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; }; stage.DragEnter += (s, e) => { if (json(e) != null) core.Note("여기에 놓으면 키보드를 추가합니다"); }; stage.Drop += async (s, e) => { var f = json(e); if (f != null && !asking) await core.AddKeyboard(f); };
            StateChanged += (s, e) => { Frame(WindowState == WindowState.Maximized); if (!IsVisible || splash != null) { Shape(tile, 0); return; } if (WindowState != WindowState.Minimized) Appear(.5); };
            core.Changed += Refresh; core.Changed += Perch; core.Ask = Ask;
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += (s, e) => { if (Settings.Now.Mode == 2) Dispatcher.BeginInvoke(new Action(() => { bool was = Theme.Light; Settings.Apply(); if (was != Theme.Light) Restyle(); })); };
            ContentRendered += async (s, e) => { await Open(); Perch(); if (Bench.File != null) { await Task.Delay(1200); await Bench.Run(new Dictionary<string, Action> { { "mouse", () => Go("mouse") }, { "keyboard", () => Go("keyboard") }, { "settings", () => Go("settings") }, { "sheet", Palette }, { "unsheet", () => Shut(false) }, { "home", () => Go("home") }, { "pointer", () => { int n = 0; var t = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(8) }; t.Tick += (a, b) => { n++; Backdrop.Look(Math.Sin(n / 12.0), Math.Cos(n / 15.0)); if (n > 110) t.Stop(); }; t.Start(); } }, { "theme", () => Change(() => Settings.Now.Mode = 1, true) } }); return; } timer.Start(); };
            timer = new DispatcherTimer { Interval = Often }; timer.Tick += async (s, e) => { if (!asking && !closing && Settings.Now.AutoScan) await core.Poll(); };
        }

        // ---- window ----
        void Frame(bool max) { var m = new Thickness(max ? 0 : Edge); double r = max ? 0 : Corner; stage.Margin = rim.Margin = shadow.Margin = m; clip.RadiusX = clip.RadiusY = r; rim.CornerRadius = new CornerRadius(r); shadow.Visibility = max ? Visibility.Hidden : Visibility.Visible; rim.Visibility = max ? Visibility.Hidden : Visibility.Visible; }
        /// <summary>The first scan runs behind the opening. A slow device never holds the app back for more than a few seconds.</summary>
        async Task Open()
        {
            Appear(.8); if (splash == null) logo.Open(.15); else splash.Play();
            Go("home"); var scan = core.Scan(); Action shelve = () => { greeted = true; layoutKey = null; Shelve(); };
            if (splash != null)
            {
                await Task.Delay(TimeSpan.FromSeconds(Splash.Least)); await Task.WhenAny(scan, Task.Delay(2600)); bool found = scan.IsCompleted; if (found) shelve();
                splash.Leave(host, () => logo, () => { Veil(1, .28); Shape(false, .8); double d = .16; foreach (var p in parts["home"]) { Motion.Rise(p, d, 34); d += .06; } }, () => { host.Children.Remove(splash); splash = null; });
                if (found) return;
            }
            await scan; shelve();
        }
        bool tile;
        /// <summary>Hides or shows the window itself, leaving only the mark in front of it.</summary>
        void Veil(double to, double sec, double delay = 0) { foreach (var e in new UIElement[] { stage, rim, shadow }) { if (sec == 0) { e.BeginAnimation(OpacityProperty, null); e.Opacity = to; } else Motion.To(e, OpacityProperty, to, sec, null, delay); } }
        /// <summary>The window is either whole or a small shape in the middle, as large as the mark. Everything seen of it (glass, rim, shadow) goes from one to the other together.</summary>
        void Shape(bool small, double sec, double delay = 0)
        {
            tile = small; bool max = WindowState == WindowState.Maximized; double w = stage.ActualWidth, h = stage.ActualHeight, tw = Math.Min(w, Splash.W), th = Math.Min(h, Splash.H), edge = max ? 0 : Edge, round = max && !small ? 0 : Corner;
            var r = small ? new Rect((w - tw) / 2, (h - th) / 2, tw, th) : new Rect(0, 0, w, h); var m = new Thickness(edge + r.X, edge + r.Y, edge + r.X, edge + r.Y); if (small) rim.CornerRadius = new CornerRadius(Corner);
            if (sec == 0 || Motion.Reduced)
            {
                clip.BeginAnimation(RectangleGeometry.RectProperty, null); rim.BeginAnimation(MarginProperty, null); shadow.BeginAnimation(MarginProperty, null); clip.BeginAnimation(RectangleGeometry.RadiusXProperty, null); clip.BeginAnimation(RectangleGeometry.RadiusYProperty, null);
                clip.Rect = r; rim.Margin = shadow.Margin = m; clip.RadiusX = clip.RadiusY = round; return;
            }
            var len = TimeSpan.FromSeconds(sec); var at = TimeSpan.FromSeconds(delay); var ease = small ? Motion.Glide : Motion.Smooth;
            var edges = new System.Windows.Media.Animation.ThicknessAnimation { To = m, Duration = len, BeginTime = at, EasingFunction = ease }; var body = new System.Windows.Media.Animation.RectAnimation { To = r, Duration = len, BeginTime = at, EasingFunction = ease };
            body.Completed += (s, e) => { if (tile == small && !small) { Shape(false, 0); Frame(WindowState == WindowState.Maximized); } };
            clip.BeginAnimation(RectangleGeometry.RectProperty, body); rim.BeginAnimation(MarginProperty, edges); shadow.BeginAnimation(MarginProperty, edges); Motion.To(clip, RectangleGeometry.RadiusXProperty, round, sec, ease, delay); Motion.To(clip, RectangleGeometry.RadiusYProperty, round, sec, ease, delay);
        }
        void Appear(double sec) { Motion.To(host, OpacityProperty, 1, sec * .5); Motion.Scale(host, 1, sec, Motion.Soft, 0, .93); }
        void Zoom() { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; }
        void Tuck() { Motion.To(host, OpacityProperty, 0, .17); Motion.Scale(host, .92, .2); After(.18, () => { WindowState = WindowState.Minimized; }); }
        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            base.OnClosing(e); if (closing) return; if (ending) { closing = true; if (tray != null) tray.Dispose(); return; } // Windows is signing out and does not wait
            if (!leaving && Settings.Now.Tray) { e.Cancel = true; Stow(); return; }
            if (core.Busy) { e.Cancel = true; if (leaving) After(.3, Close); else core.Note("장치 작업이 끝난 뒤 닫을 수 있습니다."); return; } // never cut a device write short
            closing = true; e.Cancel = true; timer.Stop(); Door.Leave(); if (tray != null) tray.Dispose(); tray = null; if (!IsVisible) { Dispatcher.BeginInvoke(new Action(Application.Current.Shutdown)); return; }
            IsHitTestVisible = false; Bye(Close);
        }

        // ---- background ----
        static readonly TimeSpan Often = TimeSpan.FromMilliseconds(1700), Seldom = TimeSpan.FromSeconds(30); // unseen, a wireless mouse is spoken to every 2 minutes only
        /// <summary>The icon is there while the window is not, and always when Hayen is to stay after closing.</summary>
        void Perch()
        {
            if (closing) return; bool need = Settings.Now.Tray || !IsVisible; if (need && tray == null) tray = new Tray(Reveal, Quit); else if (!need && tray != null) { tray.Dispose(); tray = null; }
            if (tray != null) { var p = Settings.Now.AutoScan ? core.MsPower : null; tray.Tell(p == null ? "" : core.Ms.Name + " " + p.Percent + "%"); }
        }
        /// <summary>Starts without a window, as Windows does at sign-in when the user asked for it.</summary>
        public void Quiet() { timer.Interval = Seldom; timer.Start(); Perch(); var scan = core.Scan(); }
        void Stow()
        {
            if (asking) Shut(false); int turn = ++stowed; Bye(() => { if (closing || turn != stowed) return; Hide(); Back(); Shape(false, 0); timer.Interval = Seldom; Perch(); });
        }
        /// <summary>Brings the window up from the icon, the taskbar or behind other windows.</summary>
        public async void Reveal()
        {
            if (closing) return; bool hidden = !IsVisible; stowed++; timer.Interval = Often; Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; else if (seen) { if (going) Back(); if (hidden) Shape(true, 0); Shape(false, .7); Appear(.5); }
            bool first = !seen; seen = true; Activate(); Perch(); if (hidden && !first && Settings.Now.AutoScan) await core.Poll();
        }
        bool going;
        /// <summary>Closing, to the background or for good: the opening in reverse, with the mark undrawing itself.</summary>
        void Bye(Action then)
        {
            if (splash != null || Motion.Reduced) { Motion.To(host, OpacityProperty, 0, .2); After(.21, then); return; }
            going = true; splash = new Splash(); host.Children.Add(splash); splash.Farewell(host, logo); Shape(true, Splash.Shrink, .04); Veil(0, .26, .36); Motion.To(frosted, OpacityProperty, 0, .24, Motion.Glide); After(Splash.Out, then);
        }
        /// <summary>Puts the app back as it was before Bye, for the next time it is opened.</summary>
        void Back() { if (!going) return; going = false; host.Children.Remove(splash); splash = null; logo.Opacity = 1; Veil(1, 0); frosted.BeginAnimation(OpacityProperty, null); frosted.Opacity = 1; }
        public void Quit() { leaving = true; Close(); }
        public void SignOut() { ending = true; }
        public static void After(double sec, Action a) { var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(sec) }; t.Tick += (s, e) => { t.Stop(); a(); }; t.Start(); }

        [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct MinMax { public PT Reserved, MaxSize, MaxPosition, MinTrack, MaxTrack; }
        [StructLayout(LayoutKind.Sequential)] struct RC { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public int Size; public RC Monitor, Work; public int Flags; }
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, int f);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MonitorInfo i);
        [StructLayout(LayoutKind.Sequential)] struct BlurBehind { public int Flags; public bool Enable; public IntPtr Region; public bool Transition; }
        [DllImport("dwmapi.dll")] static extern int DwmEnableBlurBehindWindow(IntPtr h, ref BlurBehind b);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr z, int x, int y, int w, int t, int f);
        int Edges(IntPtr l)
        {
            if (WindowState != WindowState.Normal) return 1; long v = l.ToInt64(); var p = PointFromScreen(new Point((short)(v & 0xFFFF), (short)(v >> 16 & 0xFFFF))); double e = Edge * fit + 4; bool L = p.X < e, R = p.X > ActualWidth - e, T = p.Y < e, B = p.Y > ActualHeight - e;
            return T ? L ? 13 : R ? 14 : 12 : B ? L ? 16 : R ? 17 : 15 : L ? 10 : R ? 11 : 1;
        }
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e); var hwnd = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(hwnd).CompositionTarget.BackgroundColor = Colors.Transparent; var none = CreateRectRgn(0, 0, -1, -1); var bb = new BlurBehind { Flags = 3, Enable = true, Region = none }; DwmEnableBlurBehindWindow(hwnd, ref bb); DeleteObject(none);
            int noFrame = 1, square = 1, noBorder = unchecked((int)0xFFFFFFFE); DwmSetWindowAttribute(hwnd, 2, ref noFrame, 4); DwmSetWindowAttribute(hwnd, 33, ref square, 4); DwmSetWindowAttribute(hwnd, 34, ref noBorder, 4);
            ((HwndSource)PresentationSource.FromVisual(this)).AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
            {
                if (msg == 0x83 && w != IntPtr.Zero) { handled = true; return IntPtr.Zero; } // the client area is the whole window
                if (msg == 0x84) { handled = true; return new IntPtr(Edges(l)); }
                if (msg == 0x86) { handled = true; return new IntPtr(1); } // never paint a system caption
                if (msg == 0x24) // keep the maximised window off the taskbar
                {
                    var mi = new MonitorInfo(); mi.Size = Marshal.SizeOf(typeof(MonitorInfo)); var m = MonitorFromWindow(h, 2);
                    if (GetMonitorInfo(m, ref mi))
                    {
                        var mm = (MinMax)Marshal.PtrToStructure(l, typeof(MinMax)); mm.MaxPosition.X = mi.Work.L - mi.Monitor.L; mm.MaxPosition.Y = mi.Work.T - mi.Monitor.T; mm.MaxSize.X = mi.Work.R - mi.Work.L; mm.MaxSize.Y = mi.Work.B - mi.Work.T;
                        double k = VisualTreeHelper.GetDpi(this).DpiScaleX; mm.MinTrack.X = (int)(MinWidth * k); mm.MinTrack.Y = (int)(MinHeight * k); Marshal.StructureToPtr(mm, l, true); handled = true;
                    }
                }
                else if (msg == 0x219 && timer != null && timer.IsEnabled) { timer.Stop(); timer.Start(); } // USB change: let it settle first
                return IntPtr.Zero;
            });
            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, 0x37); // apply the frame change
        }

        // ---- shell ----
        readonly Dictionary<string, Tap> nav = new Dictionary<string, Tap>(); readonly Dictionary<string, SolidColorBrush> navInk = new Dictionary<string, SolidColorBrush>(); Border navThumb; TextBlock title, sub, toast, toastIcon; Glass pill; Canvas flight;
        static readonly string[] Order = { "home", "keyboard", "mouse", "settings", "scan" };

        void Cover() { if (stage.ActualWidth < 1) return; Backdrop.Resize(stage.ActualWidth, stage.ActualHeight); var a = Backdrop.Area; back.Width = a.Width; back.Height = a.Height; Canvas.SetLeft(back, a.X); Canvas.SetTop(back, a.Y); }

        /// <summary>Rebuilds the interface in the new look and opens it as a growing circle from the pointer.</summary>
        void Restyle()
        {
            if (closing) return; if (asking) { restyle = true; return; }
            var old = layer; string at = here; int focus = settingTaps.FindIndex(t => t.IsKeyboardFocused); old.IsHitTestVisible = false; KeyboardNavigation.SetTabNavigation(old, KeyboardNavigationMode.None);
            Motion.Instant = true; try { Build(); Go(at); stage.UpdateLayout(); } finally { Motion.Instant = false; } Play();
            Panel.SetZIndex(old, 1); if (focus >= 0 && focus < settingTaps.Count) settingTaps[focus].Focus();
            if (Motion.Reduced || quiet) { quiet = false; stage.Children.Remove(old); return; }
            var p = Mouse.GetPosition(stage); double w = stage.ActualWidth, h = stage.ActualHeight; if (p.X < 0 || p.Y < 0 || p.X > w || p.Y > h) p = new Point(w / 2, h / 2);
            double far = Math.Sqrt(Math.Pow(Math.Max(p.X, w - p.X), 2) + Math.Pow(Math.Max(p.Y, h - p.Y), 2)); var hole = new EllipseGeometry(p, 0, 0); old.Clip = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, w, h)), hole);
            Motion.To(hole, EllipseGeometry.RadiusXProperty, far, .75); Motion.To(hole, EllipseGeometry.RadiusYProperty, far, .75, null, 0, null, () => stage.Children.Remove(old));
        }
        bool restyle, quiet;

        void Build()
        {
            keyList = null; Dispatcher.BeginInvoke(new Action(() => KeyList()), DispatcherPriority.ApplicationIdle); here = ""; shown = null; rowsKey = null; drawn = null; caps.Clear(); parts.Clear(); page.Clear(); nav.Clear(); navInk.Clear(); settingTaps.Clear();
            FontFamily = Ui.Face(); Foreground = Ui.W(1); stage.Background = Ui.S(Theme.Base); rim.BorderBrush = Theme.Light ? new LinearGradientBrush(Color.FromArgb(230, 255, 255, 255), Ui.C(.22), 60) : new LinearGradientBrush(Ui.C(.38), Ui.C(.10), 60);
            back = new Image { Source = Backdrop.Sharp, Stretch = Stretch.Fill, RenderTransform = Backdrop.Shift }; content = new Grid(); pages = new Grid(); layer = new Grid { Background = Ui.S(Theme.Base) }; frosted = new Grid { Children = { content } }; layer.Add(new Canvas { Children = { back } }, frosted); stage.Children.Insert(0, layer); Cover();
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(248) }); content.ColumnDefinitions.Add(new ColumnDefinition());
            // sidebar
            var side = new Glass(24, .045, .5, 26).At(16, 16, 12, 16); content.Children.Add(side); var sideIn = Ui.Rows("Auto", "Auto", "*", "Auto").At(16, 24, 16, 20); side.Children.Add(sideIn);
            logo = new Logo(26); logo.MouseEnter += (s, e) => logo.Nudge();
            sideIn.Children.Add(Ui.Row(logo, Logo.Word(15, 3.8, FontWeights.Bold).At(12)).At(6, 0, 0, 26));
            var navBox = new Grid().Cell(0, 1); sideIn.Children.Add(navBox);
            navThumb = new Border { Height = 44, CornerRadius = new CornerRadius(22), Background = Ui.S(Theme.Solid), VerticalAlignment = VerticalAlignment.Top, Opacity = 0 }; Motion.Rig(navThumb); navBox.Children.Add(navThumb);
            var list = new StackPanel(); navBox.Children.Add(list);
            NavItem(list, "home", "\uE80F", "내 장비"); NavItem(list, "keyboard", "\uE765", "키보드"); NavItem(list, "mouse", "\uE962", "마우스"); NavItem(list, "settings", "\uE713", "설정");
            sideIn.Children.Add(Ui.Col(Links(), Ui.Text("Version 0.41", 12.5, .8, FontWeights.SemiBold), Ui.Text(demo ? "데모 · 실제 장치 아님" : "Windows", 12, .55).At(0, 3)).At(8).Cell(0, 3));

            var main = Ui.Rows("Auto", "*", "Auto").At(4, 18, 20, 14).Cell(1); content.Children.Add(main);
            var head = Ui.Cols("*", "Auto", "Auto").At(4, 8, 0, 16); main.Children.Add(head);
            title = Ui.Text("", 30, 1, FontWeights.SemiBold); sub = Ui.Text("", 13.5, .62); head.Children.Add(Ui.Col(title, sub.At(1, 3)));
            refresh = new Pill("다시 검색", async () => await core.Scan(), false, 38, "\uE72C").At(0, 2, 14); refresh.VerticalAlignment = VerticalAlignment.Top; head.Children.Add(refresh.Cell(1));
            var ctl = Ui.Row(new Round("\uE921", "최소화", Tuck, 34, 10).At(0, 0, 8), new Round("\uE922", "최대화", Zoom, 34, 10).At(0, 0, 8), new Round("\uE8BB", "닫기", Close, 34, 10)); ctl.VerticalAlignment = VerticalAlignment.Top; head.Children.Add(ctl.At(0, 4).Cell(2));
            main.Children.Add(pages.Cell(0, 1)); BuildHome(); BuildKeyboard(); BuildMouse(); BuildScan(); BuildSettings();
            foreach (var g in page.Values) { g.Visibility = Visibility.Hidden; pages.Children.Add(g); }

            // status capsule: grows and shrinks with its message
            pill = new Glass(20, .07, .5, 13) { Height = 40, HorizontalAlignment = HorizontalAlignment.Center, Width = 120 }; toastIcon = Ui.Icon("\uE73E", 11, .85).At(18, 0, 10); toast = Ui.Text("", 13, .9);
            toast.TextTrimming = TextTrimming.None; pill.Children.Add(new Grid { ClipToBounds = true, Children = { Ui.Row(toastIcon, toast) } }); Motion.Rig(toastIcon); AutomationProperties.SetLiveSetting(toast, AutomationLiveSetting.Polite); main.Children.Add(pill.At(0, 14).Cell(0, 2));
            flight = new Canvas { IsHitTestVisible = false }; content.Children.Add(flight.Cell(0, 0, 2));
        }
        // ---- connection lights ----
        class Lamp { public Border Dot; public TextBlock Name; public Grid Row; public string Seen; }
        readonly Lamp[] lamps = new Lamp[2];
        /// <summary>Always visible: a filled dot means the device is connected, an empty ring means it is not.</summary>
        FrameworkElement Links()
        {
            var c = new StackPanel { Margin = new Thickness(0, 0, 8, 16) }; c.Children.Add(Ui.Text("연결 상태", 12, .55, FontWeights.SemiBold).At(0, 0, 0, 8));
            for (int i = 0; i < 2; i++)
            {
                var l = lamps[i] = new Lamp { Dot = new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(4.5), BorderThickness = new Thickness(1.5), BorderBrush = Ui.W(.45), Margin = new Thickness(1, 1, 10, 0) }, Name = Ui.Text("미연결", 12, .62) }; Motion.Rig(l.Dot);
                l.Row = Ui.Cols("Auto", "*").At(0, 0, 0, 9); l.Row.Add(l.Dot, Ui.Col(Ui.Text(i == 0 ? "키보드" : "마우스", 13, 1, FontWeights.SemiBold), l.Name).Cell(1)); c.Children.Add(l.Row);
            }
            return c;
        }
        void Light()
        {
            for (int i = 0; i < 2; i++)
            {
                var l = lamps[i]; var all = core.Items.Where(x => x.Keyboard == (i == 0)).ToList(); var on = all.Where(x => !x.Asleep).ToList(); string text = on.Count > 0 ? on[0].Name + (on.Count > 1 ? " +" + (on.Count - 1) : "") : L.T(all.Count > 0 ? "대기 중" : "미연결"), key = on.Count + text; if (key == l.Seen) continue;
                bool was = l.Dot.Background != null; l.Seen = key; Ui.Swap(l.Name, text); l.Dot.Background = on.Count > 0 ? Ui.W(1) : null; l.Dot.BorderThickness = new Thickness(on.Count > 0 ? 0 : 1.5); if (on.Count > 0 && !was && !Motion.Instant) Motion.Scale(l.Dot, 1, .9, Motion.Bouncy, .1, 2.2);
                AutomationProperties.SetName(l.Row, L.T(i == 0 ? "키보드" : "마우스") + ": " + (on.Count > 0 ? L.T("연결됨") + ", " + text : text));
            }
        }
        void NavItem(Panel list, string id, string icon, string text)
        {
            var ink = Ui.W(.8); var t = new NavTap(icon, text, ink); t.Click += (s, e) => Go(id); nav[id] = t; navInk[id] = ink; list.Children.Add(t);
        }
        class NavTap : Tap
        {
            public NavTap(string icon, string text, Brush ink) : base(22)
            {
                Height = 44; Margin = new Thickness(0, 0, 0, 6); PressScale = .96; AutomationProperties.SetName(this, L.T(text)); var i = Ui.Icon(icon, 14.6); var l = Ui.Text(text, 14, 1, FontWeights.SemiBold); i.Foreground = l.Foreground = ink; i.Width = 20;
                Body.Children.Add(Ui.Row(i.At(16, 0, 11), l.At(0, 0, 0, 1)));
            }
        }

        void Go(string id, Image from = null)
        {
            if (id == here) return; int dir = Math.Sign(Array.IndexOf(Order, id) - Array.IndexOf(Order, here)); if (here == "") dir = 1;
            Rect? start = null; if (from != null && !Motion.Reduced && from.IsLoaded && content.IsAncestorOf(from)) start = from.TransformToAncestor(content).TransformBounds(new Rect(from.RenderSize));
            if (here != "") { var old = page[here]; old.IsHitTestVisible = false; Motion.To(old, OpacityProperty, 0, .16, null, 0, null, () => { if (page[here] != old) old.Visibility = Visibility.Hidden; }); Motion.Scale(old, .975, .2); }
            here = id; var g = page[id]; g.Visibility = Visibility.Visible; g.IsHitTestVisible = true; g.BeginAnimation(OpacityProperty, null); g.Opacity = 1; Motion.Scale(g, 1, .01);
            double d = .07; if (!Motion.Instant) foreach (var p in parts[id]) { Motion.Rise(p, d, 34 * dir); d += .055; }
            string shown = id == "scan" ? "settings" : id; int n = Array.IndexOf(Order, shown); var x = Motion.Rig(navThumb); bool first = navThumb.Opacity < .5;
            Motion.To(navThumb, OpacityProperty, 1, .3); Motion.To(x.T, TranslateTransform.YProperty, n * 50, first ? .01 : .6, Motion.Soft);
            if (!first) Motion.To(x.S, ScaleTransform.ScaleYProperty, 1.16, .13, null, 0, null, () => Motion.To(x.S, ScaleTransform.ScaleYProperty, 1, .5, Motion.Bouncy));
            foreach (var k in navInk) Motion.Colour(k.Value, k.Key == shown ? Theme.OnSolid : Ui.C(.8));
            var t = new Dictionary<string, string[]> { { "home", new[] { "내 장비", "지금 연결된 장치입니다. 새 장치는 연결하면 자동으로 나타납니다." } }, { "keyboard", new[] { "키보드", "위쪽 칸에서 바꿀 항목을 고르세요." } }, { "mouse", new[] { "Ninjutso Ten Air", "값을 바꾼 뒤 적용을 누르면 실제 마우스에 반영됩니다." } }, { "scan", new[] { "연결 진단", "검색된 HID 인터페이스 · 읽기 전용" } }, { "settings", new[] { "설정", "화면과 동작을 원하는 대로 바꿔 보세요." } } }[id];
            Ui.Swap(title, t[0]); Ui.Swap(sub, t[1]);
            if (id == "mouse") { Ui.Swap(title, info.Name); Ui.Swap(sub, info.Sub); }
            if (id == "keyboard") Cascade();
            if (id == "mouse" && !Motion.Instant) { stirred = false; since = Environment.TickCount; rest = Mouse.GetPosition(this); wish = null; if (from != null && (deep || film != null)) Side(false); }
            if (start.HasValue && id == "mouse") Fly(from, start.Value, hero);
            Refresh();
        }
        /// <summary>Carries the product photo from its card into the next page.</summary>
        void Fly(Image src, Rect a, Image dst)
        {
            pages.UpdateLayout(); dst.BeginAnimation(OpacityProperty, null); dst.Opacity = 0; // a film shown earlier may still hold it
            var b = Fitted(dst);
            var im = new Image { Source = src.Source, Width = b.Width, Height = b.Height, Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); var x = Motion.Rig(im, 0, 0); flight.Children.Add(im); a = Fitted(src, a);
            Canvas.SetLeft(im, b.X); Canvas.SetTop(im, b.Y);
            Motion.To(x.T, TranslateTransform.XProperty, 0, .72, Motion.Soft, 0, a.X - b.X); Motion.To(x.T, TranslateTransform.YProperty, 0, .72, Motion.Soft, 0, a.Y - b.Y);
            Motion.To(x.S, ScaleTransform.ScaleXProperty, 1, .72, Motion.Soft, 0, a.Width / b.Width); Motion.To(x.S, ScaleTransform.ScaleYProperty, 1, .72, Motion.Soft, 0, a.Height / b.Height, () => { dst.Opacity = 1; flight.Children.Remove(im); });
        }
        Rect Fitted(Image i, Rect? box = null)
        {
            // position on the settled layout, ignoring the entrance animation still running on its ancestors
            Rect r; if (box.HasValue) r = box.Value; else { var p = new Point(); FrameworkElement e = i; while (e != content && e != null) { var v = VisualTreeHelper.GetOffset(e); p.Offset(v.X, v.Y); e = VisualTreeHelper.GetParent(e) as FrameworkElement; } r = new Rect(p, i.RenderSize); }
            double q = i.Source.Width / i.Source.Height, w = Math.Min(r.Width, r.Height * q), h = w / q; return new Rect(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h);
        }

        // ---- home ----
        class Card { public Item Item; public bool Acting; public string Look; public Glass Box; public TextBlock Name, Status; public Pill Open; public Border Dot; public SolidColorBrush DotFill; public Image Photo; public Figure Art; public Gauge Cell; }
        readonly List<Card> cards = new List<Card>(); Grid shelf; Glass nothing; string layoutKey;
        void BuildHome()
        {
            var g = new Grid(); page["home"] = g; shelf = new Grid(); cards.Clear(); layoutKey = null; parts["home"] = new FrameworkElement[0];
            nothing = new Glass(28, .045, .55, 30, true) { Width = 470, Height = 300, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Visibility = Visibility.Collapsed };
            var a = Ui.Text("연결된 장치가 없습니다", 20, 1, FontWeights.SemiBold); var b = Ui.Text("키보드나 마우스를 연결하면 여기에 자동으로 나타납니다.", 13.5, .68); a.HorizontalAlignment = b.HorizontalAlignment = HorizontalAlignment.Center; var col = Ui.Col(Ui.Icon("\uE88E", 52, .85).At(0, 0, 0, 22), a, b.At(0, 8)); col.VerticalAlignment = VerticalAlignment.Center; nothing.Children.Add(col);
            g.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = shelf, Focusable = false }, nothing);
        }
        /// <summary>A device that just came or went, and since when.</summary>
        class Act
        {
            public bool Out; public Item Item; public int Slot; readonly int start = Environment.TickCount; public double Age { get { return (Environment.TickCount - start) / 1000.0; } }
            public const double Fade = (1 - Figure.Outline) * Figure.Back, Hold = .7, Undraw = Figure.Outline * Figure.Back, All = Fade + Hold + Undraw + .15;
            public double Stage { get { double t = Age; return !Out ? Math.Min(1, t / Figure.Sec) : t < Fade ? 1 - t / Figure.Back : t < Fade + Hold ? Figure.Outline : Math.Max(0, Figure.Outline - (t - Fade - Hold) / Figure.Back); } }
        }
        readonly Dictionary<int, Act> acts = new Dictionary<int, Act>(); readonly Dictionary<int, bool> faint = new Dictionary<int, bool>(); List<Item> known;
        /// <summary>The connected devices, and for a moment those just unplugged. Only what changes while the window is on this page is acted out.</summary>
        List<Item> Cast()
        {
            var live = core.Items; if (!greeted) return live; if (known == null) { known = live.ToList(); foreach (var x in live) faint[x.Id] = x.Asleep; return live; } bool show = here == "home" || here == "";
            foreach (var x in live)
            {
                if (known.Any(k => k.Id == x.Id)) continue; faint[x.Id] = x.Asleep; // one that was faint only brightens when it wakes, however soon
                if (show && !x.Asleep) acts[x.Id] = new Act { Item = x }; else acts.Remove(x.Id);
            }
            foreach (var x in known.Where(k => !live.Any(l => l.Id == k.Id)))
            {
                acts.Remove(x.Id); if (!show || live.Any(l => !l.Asleep && l.Name == x.Name)) continue; // the same mouse now on its cable, for one
                var a = acts[x.Id] = new Act { Out = true, Item = x.Left(), Slot = known.IndexOf(x) }; After(Act.All, () => { Act b; if (acts.TryGetValue(a.Item.Id, out b) && b == a) { acts.Remove(a.Item.Id); if (!closing) Shelve(); } });
            }
            known = live.ToList(); var all = live.ToList(); foreach (var a in acts.Values.Where(v => v.Out).OrderBy(v => v.Slot)) all.Insert(Math.Min(a.Slot, all.Count), a.Item); return all;
        }
        /// <summary>Starts, or takes up again, what the cards have to show. A card built without motion waits for this.</summary>
        void Play()
        {
            if (Motion.Instant) return;
            foreach (var x in cards.ToList())
            {
                var c = x; Act a; bool was; if (!c.Item.Gone) { if (!faint.TryGetValue(c.Item.Id, out was)) was = c.Item.Asleep; if (was != c.Item.Asleep) c.Art.Dim(c.Item.Asleep, was); else if (!c.Acting) c.Art.Dim(was, was); faint[c.Item.Id] = c.Item.Asleep; }
                if (c.Acting || !acts.TryGetValue(c.Item.Id, out a)) continue; c.Acting = true; double t = a.Age, stage = a.Stage;
                if (!a.Out) { c.Art.Run(stage, 1, () => { Act b; if (!acts.TryGetValue(c.Item.Id, out b) || b != a) return; acts.Remove(c.Item.Id); c.Acting = false; Ui.Swap(c.Status, c.Item.Status); Motion.Scale(c.Dot, 1, .8, Motion.Bouncy, 0, 2); }); continue; }
                Action undraw = () => { if (!cards.Contains(c)) return; c.Art.Run(a.Stage, 0); Motion.To(c.Box, OpacityProperty, 0, .35, null, Act.Undraw - .3); };
                if (t < Act.Fade) c.Art.Run(stage, Figure.Outline, () => After(Act.Hold, undraw)); else After(Math.Max(.01, Act.Fade + Act.Hold - t), undraw);
            }
        }
        /// <summary>One card per connected device. A card is rebuilt only when its device changes what it can do.</summary>
        void Shelve()
        {
            var items = Cast(); foreach (var c in cards) { var it = items.FirstOrDefault(x => x.Id == c.Item.Id); if (it != null) { c.Item = it; c.Cell.Set(it.Power); if (!acts.ContainsKey(it.Id)) Ui.Swap(c.Status, it.Status); Ui.Swap(c.Name, it.Name); } }
            int n = items.Count; string key = string.Join("|", items.Select(Look)); if (key == layoutKey) { Play(); return; } layoutKey = key;
            bool small = n > 3; int cols = n < 2 ? 1 : n == 2 ? 2 : 3; double tall = small ? 266 : 546; var had = cards.ToList(); cards.Clear(); shelf.Children.Clear(); shelf.ColumnDefinitions.Clear(); shelf.RowDefinitions.Clear(); shelf.Width = n == 1 ? 434 : double.NaN; shelf.HorizontalAlignment = n == 1 ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
            for (int i = 0; i < cols; i++) { if (i > 0) shelf.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); shelf.ColumnDefinitions.Add(new ColumnDefinition()); } for (int i = 0; i < (n + cols - 1) / cols; i++) shelf.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            double d = .04;
            for (int i = 0; i < n; i++)
            {
                var c = MakeCard(items[i], small); cards.Add(c); int cx = i % cols, cy = i / cols; c.Box.Margin = new Thickness(0, cy == 0 ? 0 : 14, 0, 0); c.Box.Height = tall; shelf.Children.Add(c.Box.Cell(cx * 2, cy));
                if (Motion.Instant || here != "home") continue; if (!had.Any(x => x.Item.Id == c.Item.Id)) { Motion.Rise(c.Box, d, 34); d += .06; } else if (had.Count != n) Motion.Scale(c.Box, 1, .6, Motion.Soft, 0, .97);
            }
            parts["home"] = cards.Select(c => (FrameworkElement)c.Box).ToArray(); bool none = n == 0 && greeted; if (none) parts["home"] = new FrameworkElement[] { nothing }; if (none && nothing.Visibility != Visibility.Visible && !Motion.Instant) Motion.Rise(nothing, .05, 24); nothing.Visibility = none ? Visibility.Visible : Visibility.Collapsed; Play();
        }
        bool greeted;
        static string Look(Item x) { return x.Key + (x.Gone ? "g" : x.View ? "v" : x.Ready ? "r" : x.Asleep ? "z" : "-") + x.Url + x.Name + (x.Def == null ? "" : x.Def.Keys.Count.ToString()); }
        Card MakeCard(Item it, bool small)
        {
            var c = new Card { Item = it, Look = Look(it) }; var g = c.Box = new Glass(small ? 24 : 28, .045, .6, 30, true); double pad = small ? 16 : 22; var r = Ui.Rows("*", "Auto", "Auto", "Auto").At(pad, pad, pad, pad); g.Children.Add(r); var space = small ? new Thickness(6, 2, 6, 10) : new Thickness(10, 14, 10, 24);
            c.Art = new Figure(it, it.Keyboard ? small ? 214 : 330 : 264, small ? 104 : 190) { Margin = space }; c.Photo = c.Art.Full;
            Motion.Rig(c.Art); r.Children.Add(c.Art); Act act; acts.TryGetValue(it.Id, out act); if (act != null) c.Art.SetValue(Figure.StageProperty, act.Stage); bool dim; if (faint.TryGetValue(it.Id, out dim)) c.Art.Dim(dim, dim);
            g.MouseEnter += (s, e) => { Motion.Scale(c.Art, 1.045, .7, Motion.Soft); Motion.To(Motion.Rig(c.Art).T, TranslateTransform.YProperty, -7, .7, Motion.Soft); };
            g.MouseLeave += (s, e) => { Motion.Scale(c.Art, 1, .7, Motion.Soft); Motion.To(Motion.Rig(c.Art).T, TranslateTransform.YProperty, 0, .7, Motion.Soft); };
            c.Name = Ui.Text(it.Name, small ? 16.5 : 21, 1, FontWeights.SemiBold).At(4); c.Name.ToolTip = null; r.Children.Add(c.Name.Cell(0, 1));
            c.DotFill = Ui.W(it.Ready ? 1 : .4); c.Dot = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = c.DotFill, Margin = new Thickness(5, 1, 9, 0) }; Motion.Rig(c.Dot); if (it.Ready && !Motion.Instant) Motion.Scale(c.Dot, 1, .8, Motion.Bouncy, 0, 2);
            c.Status = Ui.Text(act != null && !act.Out ? "연결 중" : (string)it.Status, small ? 12.5 : 13.5, .7); c.Cell = new Gauge(small ? 12 : 13) { Margin = new Thickness(10, 0, 4, 0) }; c.Cell.Set(it.Power); var line = Ui.Cols("Auto", "*", "Auto").At(0, small ? 4 : 6, 0, small ? 12 : 18); line.Add(c.Dot, c.Status.Cell(1), c.Cell.Cell(2)); r.Children.Add(line.Cell(0, 2));
            double h = small ? 38 : 44;
            if (it.View)
            {
                // values can be looked at here, but changing them is up to the maker's own page
                c.Open = new Pill("공식 설정 열기", () => Web(c.Item.Url), true, h, "\uE8A7"); AutomationProperties.SetName(c.Open, it.Name + " " + L.T("공식 설정 열기")); var look = new Round("\uE890", "현재 값 보기", () => OpenItem(c)); r.Children.Add(Ui.Cols("*", "10", "Auto").Add(c.Open, look.Cell(2)).Cell(0, 3)); return c;
            }
            if (it.Ready) c.Open = new Pill("설정 열기", () => OpenItem(c), true, h); else if (it.Url != null) c.Open = new Pill("공식 설정 열기", () => Web(c.Item.Url), false, h, "\uE8A7"); if (c.Open != null) { AutomationProperties.SetName(c.Open, it.Name + " " + L.T(it.Ready ? "설정 열기" : "공식 설정 열기")); r.Children.Add(c.Open.Cell(0, 3)); } else r.Children.Add(new Border { Height = h }.Cell(0, 3));
            return c;
        }
        async void OpenItem(Card c)
        {
            var it = c.Item; await core.Use(it); var now = it.Keyboard ? core.Kb : core.Ms; if (now == null || now.Id != it.Id || here != "home") return; var live = cards.FirstOrDefault(x => x.Item.Id == it.Id); Go(it.Keyboard ? "keyboard" : "mouse", it.Keyboard || live == null ? null : live.Photo); // the page may have been rebuilt for this model meanwhile
        }
        static void Rename(Pill p, string s) { Ui.Swap(p.Label, s); AutomationProperties.SetName(p, L.T(s)); }
        static Canvas Miniature(Definition d, bool solid = false)
        {
            const double U = 20; var c = new Canvas { Width = d.Units * U, Height = d.Height * U };
            foreach (var k in d.Keys) { var b = new Border { Width = Math.Max(2, k.W * U - 3), Height = Math.Max(2, k.H * U - 3), CornerRadius = new CornerRadius(4), Background = Ui.W(solid ? 1 : .82) }; Canvas.SetLeft(b, k.X * U + 1.5); Canvas.SetTop(b, k.Y * U + 1.5); if (k.R != 0) b.RenderTransform = new RotateTransform(k.R, (k.RX - k.X) * U - 1.5, (k.RY - k.Y) * U - 1.5); c.Children.Add(b); }
            return c;
        }
        // ---- mouse ----
        Image hero; Counter dpi; DpiSlider slider; Segments presets, hz, lod; Toggle motion, hyper; Pill apply, reread, msSave, msLoad; Round less, more; TextBlock msState; Gauge cell; int[] Preset, Rates; string pageKind; MouseInfo info; Toggle snap; Pill force, msFirm; Border badge;
        Segments sides; bool deep; FrameworkElement[] plain; FrameworkElement more2; readonly List<Action<MouseProfile, bool>> extras = new List<Action<MouseProfile, bool>>();
        Scene scene; string film, idle; StackPanel told; TextBlock toldName, toldWhat; int hush;
        static readonly Dictionary<string, string[]> Said = new Dictionary<string, string[]> { { "lod", new[] { "Lift-off distance", "마우스를 들었을 때 센서가 멈추는 높이입니다. 낮을수록 빨리 멈춥니다." } }, { "hz", new[] { "폴링레이트", "마우스가 1초에 움직임을 알리는 횟수입니다. 높을수록 배터리를 더 씁니다." } }, { "dpi", new[] { "DPI", "손을 움직인 거리에 비해 포인터가 얼마나 멀리 가는지 정합니다." } }, { "click", new[] { "HyperClick", "클릭이 컴퓨터에 더 빨리 전달되게 합니다." } } };
        /// <summary>Plays the film of a setting where the picture of the mouse stands. Without one the picture comes back.</summary>
        void Play(string k)
        {
            if (!Scene.Has(k)) k = null; if (k != null && k != film) { string[] s; if (!Said.TryGetValue(k, out s)) { var l = Extra.Of(k); s = new[] { l.Title, l.Hint }; } if (film == null) { toldName.Text = L.T(s[0]); toldWhat.Text = L.T(s[1]); } else { Ui.Swap(toldName, s[0]); Ui.Swap(toldWhat, s[1]); } toldWhat.Visibility = deep ? Visibility.Collapsed : Visibility.Visible; }
            film = k; Screen(); Motion.To(told, OpacityProperty, k == null ? 0 : 1, .3); Motion.To(heroArt, OpacityProperty, k == null ? heroFull : 0, .3); if (k != null) Motion.Scale(heroArt, .94, .4); else Motion.Scale(heroArt, 1, .5, Motion.Soft);
        }
        FrameworkElement heroArt; double heroFull = 1;
        /// <summary>The film follows the value on the page, applied or not.</summary>
        void Screen() { scene.Show(film, film == null ? 0 : Level(film, core.Draft)); }
        double Level(string k, MouseProfile p)
        {
            Func<int, int, double> of = (i, n) => n < 2 ? .5 : Math.Max(0, i) / (double)(n - 1); var e = info.Extras.FirstOrDefault(x => x.Key == k); if (e != null) return of(Array.IndexOf(e.Values, p.Ask(k, 0)), e.Values.Length);
            return k == "lod" ? of(p.LOD, info.Lods == null ? 1 : info.Lods.Length) : k == "hz" ? of(Array.IndexOf(Rates, p.Polling), Rates.Length) : k == "dpi" ? Math.Log(Math.Max(1.0, p.DPI / 200.0)) / Math.Log(60) : k == "motion" ? (p.Motion ? 1 : 0) : k == "click" ? (p.Hyper ? 0 : .6) : k == "ripple" ? (p.Hyper ? 1 : 0) : p.Snap ? 1 : 0;
        }
        string wish; Point rest; int since; bool stirred;
        /// <summary>A page that opens under a resting pointer must not play a film at once: that would hide the mouse just as it arrives.</summary>
        bool Stirred() { if (!stirred && Environment.TickCount - since > 800) { var v = Mouse.GetPosition(this) - rest; stirred = v.Length > 8; } return stirred; }
        /// <summary>Pointing at a setting, or reaching it with the keyboard, plays its film.</summary>
        T Tells<T>(T e, string k) where T : FrameworkElement
        {
            if (!Scene.Has(k)) return e; var box = e as Panel; if (box != null && box.Background == null) box.Background = Brushes.Transparent; Action go = () => { hush++; Play(k); }, over = () => { if (film == k) { hush++; return; } if (wish == k || !Stirred()) return; wish = k; int mine = ++hush; After(film == null ? .25 : .08, () => { if (mine != hush) return; wish = null; if (e.IsMouseOver && here == "mouse") Play(k); }); }, end = () => { wish = null; int mine = ++hush; After(1.1, () => { if (mine == hush && film != null) Play(deep ? film : null); }); };
            e.MouseEnter += (s, a) => over(); e.PreviewMouseMove += (s, a) => over(); e.MouseLeave += (s, a) => end(); e.GotKeyboardFocus += (s, a) => go(); return e;
        }
        /// <summary>The settings only some mice have, grouped, one row each.</summary>
        FrameworkElement BuildExtras()
        {
            var list = new StackPanel(); string group = null;
            foreach (var x in info.Extras)
            {
                var e = x; var t = Extra.Of(e.Key); if (t.Group != group) { list.Children.Add(Ui.Text(t.Group, 13, .6, FontWeights.SemiBold).At(2, group == null ? 0 : 14, 0, 2)); group = t.Group; }
                var hint = Ui.Text(t.Hint, 12, .6); hint.TextWrapping = TextWrapping.Wrap; hint.Margin = new Thickness(0, 3, 0, 0); var words = Ui.Col(Ui.Text(t.Title, 14.5, 1, FontWeights.SemiBold), hint).At(2, 0, 18); words.VerticalAlignment = VerticalAlignment.Center; Action<int> set = v => Draft(p => Extra.Tidy(p.With(e.Key, v), e.Key));
                var row = Ui.Cols("*", "Auto").At(0, 11, 0, 11);
                if (e.Switch) { var s = new Toggle(t.Title, () => set(1 - core.Draft.Ask(e.Key, 0))); row.Add(words, s.Cell(1)); extras.Add((p, on) => { s.Set(p.Ask(e.Key, 0) == 1); s.IsEnabled = on; }); }
                else if (e.Values.Length < 5 || e.Names != null && e.Values.Length == 5) { var names = e.Values.Select(v => e.Show(v)).ToArray(); var s = new Segments(t.Title, names, i => set(e.Values[i])) { Width = names.Length * Math.Max(66, names.Max(n => n.Length) * 8 + 26) + 8, VerticalAlignment = VerticalAlignment.Center }; if (s.Width > 300) { s.Width = double.NaN; s.Margin = new Thickness(0, 8, 0, 0); words.Margin = new Thickness(2, 0, 0, 0); row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); row.Add(words, s.Cell(0, 1, 2)); } else row.Add(words, s.Cell(1)); extras.Add((p, on) => { s.Select(Array.IndexOf(e.Values, p.Ask(e.Key, 0))); s.IsEnabled = on; }); }
                else { var s = new Bar(t.Title, 0, e.Values.Length - 1, 1, i => set(e.Values[i])) { Show = i => e.Show(e.Values[i]) }; hint.Margin = new Thickness(2, 1, 0, 5); s.Box.RowDefinitions.Insert(1, new RowDefinition { Height = GridLength.Auto }); Grid.SetRow(s, 2); s.Box.Children.Add(hint.Alone().Cell(0, 1)); s.Name2.FontSize = 14.5; s.Name2.Foreground = Ui.W(1); s.Name2.Margin = new Thickness(2, 0, 0, 0); Grid.SetColumnSpan(s.Box, 2); row.Children.Add(s.Box); extras.Add((p, on) => { s.Put(Math.Max(0, Array.IndexOf(e.Values, p.Ask(e.Key, 0)))); s.IsEnabled = on; }); }
                list.Children.Add(Tells(row, e.Key)); if (idle == null && Scene.Has(e.Key)) idle = e.Key;
            }
            var g = new Glass(28, .045, .55, 30, true).Cell(0, 0, 1, 5); g.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false, Content = list.At(0, 6, 0, 6), Margin = new Thickness(26, 12, 26, 12) }); return g;
        }
        void Side(bool d)
        {
            deep = d && more2 != null; foreach (var e in plain) e.Visibility = deep ? Visibility.Collapsed : Visibility.Visible; if (more2 != null) more2.Visibility = deep ? Visibility.Visible : Visibility.Collapsed; if (sides != null) sides.Select(deep ? 1 : 0); hush++; film = null; Play(deep ? idle : null);
            var all = parts["mouse"]; parts["mouse"] = new[] { all[0] }.Concat(deep ? new[] { more2 } : plain).Concat(new[] { all.Last() }).ToArray();
        }
        void Turn(bool d) { if (d == deep) return; Side(d); double at = 0; foreach (var e in deep ? new[] { more2 } : plain) { Motion.Rise(e, at, d ? 22 : -22); at += .05; } }
        void BuildMouse()
        {
            info = core.Info; pageKind = info.Kind + info.Name; Preset = info.Presets; Rates = info.Rates;
            var g = Ui.Rows("*", "14", "Auto"); page["mouse"] = g; var top = Ui.Cols("250", "14", "*"); g.Children.Add(top);
            var a = new Glass(28, .045, .55, 30, true); var ar = Ui.Rows("*", "Auto", "Auto", "Auto").At(20, 20, 20, 20); a.Children.Add(ar);
            hero = new Image { Source = Portrait.Mouse(info.Name), Stretch = Stretch.Uniform, MaxHeight = 218, Margin = new Thickness(0, 4, 0, 18) }; RenderOptions.SetBitmapScalingMode(hero, BitmapScalingMode.HighQuality); ar.Children.Add(hero);
            msState = Ui.Text("", 13, .75); msState.TextWrapping = TextWrapping.Wrap; msState.TextAlignment = TextAlignment.Center; msState.HorizontalAlignment = HorizontalAlignment.Center; cell = new Gauge(13, true) { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) }; ar.Children.Add(cell.Cell(0, 1)); ar.Children.Add(msState.At(0, 0, 0, 14).Cell(0, 2));
            reread = new Pill("현재 값 다시 읽기", async () => await core.ReadMouse(), false, 42, "\uE72C"); ar.Children.Add(reread.Cell(0, 3));
            sides = null; more2 = null; extras.Clear(); if (info.Extras.Length > 0) { sides = new Segments("마우스", new[] { "기본", "고급" }, i => Turn(i == 1)) { VerticalAlignment = VerticalAlignment.Top }; ar.Children.Add(sides); hero.Margin = new Thickness(0, 54, 0, 18); }
            heroArt = hero; heroFull = heroArt.Opacity; idle = film = null; scene = new Scene { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, info.Extras.Length > 0 ? 46 : 0, 0, 62) }; Motion.Rig(scene); Motion.Rig(heroArt); toldName = Ui.Text("", 13.5, 1, FontWeights.SemiBold); toldWhat = Ui.Text("", 12, .65); foreach (var x in new[] { toldName, toldWhat }) { x.TextAlignment = TextAlignment.Center; x.HorizontalAlignment = HorizontalAlignment.Center; x.TextWrapping = TextWrapping.Wrap; } toldWhat.Margin = new Thickness(0, 3, 0, 0); told = Ui.Col(toldName, toldWhat); told.VerticalAlignment = VerticalAlignment.Bottom; told.Opacity = 0; told.IsHitTestVisible = false; told.Margin = new Thickness(0, 0, 0, 12); ar.Children.Add(scene); ar.Children.Add(told);
            var right = Ui.Rows("Auto", "14", "*", "14", "Auto").Cell(2); top.Add(a, right);

            var b = new Glass(28, .045, .55, 30, true); var br = Ui.Rows("Auto", "Auto", "Auto").At(26, 16, 26, 22); b.Children.Add(br);
            dpi = new Counter { FontSize = 50, FontWeight = FontWeights.SemiBold, Foreground = Ui.W(1) }; System.Windows.Documents.Typography.SetNumeralAlignment(dpi, FontNumeralAlignment.Tabular); var unit = Ui.Text("DPI", 15, .6, FontWeights.SemiBold); unit.VerticalAlignment = VerticalAlignment.Bottom;
            badge = new Border { CornerRadius = new CornerRadius(13), Background = Ui.S(Theme.Solid), Padding = new Thickness(12, 4, 12, 5), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Opacity = 0, Child = new TextBlock { Text = L.T("적용 대기"), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Ui.S(Theme.OnSolid) } }; Motion.Rig(badge);
            br.Children.Add(new Grid().Add(Ui.Row(dpi, unit.At(10, 0, 0, 11)), badge));
            less = new Round("\uE738", "DPI 50 내리기", () => Draft(p => { p.DPI = info.Step(p.DPI, -1); return p; })); more = new Round("\uE710", "DPI 50 올리기", () => Draft(p => { p.DPI = info.Step(p.DPI, 1); return p; }));
            slider = new DpiSlider { Min = info.Min, Max = info.Max, Changed = v => Draft(p => { p.DPI = v; return p; }) }; var sl = Ui.Cols("Auto", "*", "Auto").At(0, 8, 0, 16).Cell(0, 1); sl.Add(less, slider.At(14, 0, 14).Cell(1), more.Cell(2)); br.Children.Add(sl);
            presets = new Segments("DPI", Preset.Select(v => v.ToString("N0")).ToArray(), i => Draft(p => { p.DPI = Preset[i]; return p; })); br.Children.Add(presets.Cell(0, 2)); Tells(b, "dpi"); right.Children.Add(b);

            var c = new Glass(28, .045, .55, 30, true).Cell(0, 2); var cr = Ui.Rows("*", "Auto", "Auto", "20", "Auto", "Auto", "*").At(26, 12, 26, 14); c.Children.Add(cr);
            hz = new Segments("폴링레이트", Rates.Select(v => v + " Hz").ToArray(), i => Draft(p => { p.Polling = Rates[i]; return p; })); lod = new Segments("Lift-off distance", info.Lods ?? new[] { "-" }, i => Draft(p => { p.LOD = i; return p; }));
            if (Rates.Length > 0) cr.Add(Ui.Text("폴링레이트", 13.5, .75, FontWeights.SemiBold).At(2, 0, 0, 9).Cell(0, 1), Tells(hz, "hz").Cell(0, 2)); if (info.Lods != null) cr.Add(Ui.Text("Lift-off distance", 13.5, .75, FontWeights.SemiBold).At(2, 0, 0, 9).Cell(0, 4), Tells(lod, "lod").Cell(0, 5)); right.Children.Add(c); if (Rates.Length == 0 && info.Lods == null) c.Visibility = Visibility.Hidden;

            motion = new Toggle("Motion Sync", () => Draft(p => { p.Motion = !p.Motion; return p; })); hyper = new Toggle(info.Toggles.Length > 1 ? info.Toggles[1] : "-", () => Draft(p => { p.Hyper = !p.Hyper; return p; }));
            snap = new Toggle("Angle Snap", () => Draft(p => { p.Snap = !p.Snap; return p; })); int tn = info.Toggles.Length; var d = (tn > 2 ? Ui.Cols("*", "10", "*", "10", "*") : Ui.Cols("*", "14", "*")).Cell(0, 4); if (tn > 0) d.Add(Tells(Switch(info.Toggles[0], motion), "motion"), Tells(Switch(info.Toggles[1], hyper), info.Toggles[1] == "Ripple" ? "ripple" : info.Toggles[1] == "HyperClick" ? "click" : null).Cell(2)); if (tn > 2) d.Children.Add(Tells(Switch(info.Toggles[2], snap), "snap").Cell(4)); right.Children.Add(d);
            msSave = new Pill("프로필 저장", core.SaveMouse); msLoad = new Pill("프로필 불러오기", core.LoadMouse); apply = new Pill("장비에 적용", async () => { if (info.View) Web(info.Url); else if (core.MsTrusted) await core.ApplyMouse(); else await core.TrustMouse(); }, true);
            var foot = Ui.Cols("Auto", "10", "Auto", "10", "Auto", "10", "Auto", "*", "Auto").Cell(0, 2); foot.Add(msSave, msLoad.Cell(2), (force = info.Profiles ? new Pill("내장 프로필 사용", async () => await core.UseOnboard(), false, 42, "\uE7A7") : new Pill("NinjaForce", () => Web(ForceUrl), false, 42, "\uE8A7")).Cell(4), (msFirm = new Pill("펌웨어", () => Web(info.Url), false, 42, "\uE8A7")).Cell(6), apply.Cell(8)); g.Children.Add(foot);
            if (!info.Photo && !info.Profiles) force.Visibility = Visibility.Collapsed; if (info.Url == null) { msFirm.Visibility = Visibility.Collapsed; if (info.View) apply.Visibility = Visibility.Collapsed; } parts["mouse"] = new FrameworkElement[] { a, b, c, d, foot }; plain = Rates.Length == 0 && info.Lods == null ? new FrameworkElement[] { b, d } : new FrameworkElement[] { b, c, d };
            if (info.Extras.Length > 0) right.Children.Add(more2 = BuildExtras()); Side(deep);
        }
        static Glass Switch(string s, Toggle t) { var g = new Glass(24, .045, .55, 22, true); g.Children.Add(Ui.Cols("*", "Auto").At(24, 16, 20, 16).Add(Ui.Text(s, 14.5, 1, FontWeights.SemiBold), t.Cell(1))); return g; }
        void Draft(Func<MouseProfile, MouseProfile> f) { core.Edit(f(core.Draft)); }

        // ---- diagnostics ----
        StackPanel rows; string rowsKey;
        void BuildScan()
        {
            var g = Ui.Rows("*", "14", "Auto"); page["scan"] = g; var a = new Glass(28, .045, .55, 30); rows = new StackPanel();
            var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = rows, Margin = new Thickness(14, 14, 14, 14), Focusable = false }; a.Children.Add(sv);
            var copy = new Pill("진단 정보 복사", () => { try { Clipboard.SetText(string.Join(Environment.NewLine, core.Devices)); core.Note("진단 정보 복사 완료"); } catch (Exception) { core.Note("클립보드를 사용할 수 없습니다.", true); } }, false, 42, "\uE8C8") { HorizontalAlignment = HorizontalAlignment.Left }; g.Add(a, copy.Cell(0, 2)); parts["scan"] = new FrameworkElement[] { a, copy };
        }
        void DrawRows()
        {
            string k = string.Join("\n", core.Devices); if (k == rowsKey) return; rowsKey = k; rows.Children.Clear(); double d = .1;
            if (core.Devices.Count == 0) rows.Children.Add(Ui.Text("HID 인터페이스 없음", 14, .65).At(14, 12));
            foreach (var x in core.Devices)
            {
                bool ours = x.AnyMouse || x.IsKeyboard || Brand.Of(x) != null; string tag = x.AnyMouse ? "지원" : x.IsVia && (Brand.Of(x) == null || !Brand.Of(x).Own) ? "VIA" : Brand.Of(x) != null ? "공식 웹" : ""; var r = Ui.Cols("*", "100", "130", "130", "100").At(16, 11, 16, 11); Func<string, TextBlock> mono = s => { var t = Ui.Text(s, 13, .72); t.FontFamily = new FontFamily("Cascadia Mono, Consolas"); return t; };
                r.Add(Ui.Text(string.IsNullOrWhiteSpace(x.Name) ? "HID Device" : x.Name, 13.5, ours ? 1 : .88, FontWeights.SemiBold), mono(string.Format("{0:X4}:{1:X4}", x.Vendor, x.Product)).Cell(2), mono(string.Format("{0:X4}:{1:X4}", x.Page, x.Usage)).Cell(3), Ui.Text("feature " + x.Feature, 12.5, .6).Cell(4), Ui.Text(tag, 12.5, .9, FontWeights.SemiBold).Cell(1));
                var b = new Border { CornerRadius = new CornerRadius(15), Background = Ui.W(ours ? .16 : .05), Margin = new Thickness(0, 0, 0, 6), Child = r }; b.MouseEnter += (s, e) => Motion.Colour((SolidColorBrush)b.Background, Ui.C(.13), .15); b.MouseLeave += (s, e) => Motion.Colour((SolidColorBrush)b.Background, Ui.C(ours ? .16 : .05), .4);
                rows.Children.Add(b); if (here == "scan" && d < .7) { Motion.Rise(b, d, 16); d += .03; }
            }
        }

        // ---- settings ----
        readonly List<Tap> settingTaps = new List<Tap>(); Segments mode, blur, animation; Toggle auto, online, stay, boot; Segments settingBar; readonly List<FrameworkElement> panes = new List<FrameworkElement>(); int pane; // the open tab is kept while the interface is rebuilt
        void BuildSettings()
        {
            var g = Ui.Rows("Auto", "14", "Auto"); page["settings"] = g; var now = Settings.Now;
            mode = new Segments("화면 모드", new[] { "다크", "라이트", "시스템" }, i => Change(() => Settings.Now.Mode = i, true));
            blur = new Segments("배경", new[] { "한 가지 색", "은은하게", "물결" }, i => Change(() => Settings.Now.Blur = i, true));
            animation = new Segments("애니메이션", new[] { "부드럽게", "줄이기" }, i => Change(() => Settings.Now.Calm = i == 1, false));
            auto = new Toggle("장치 자동 검색", () => Change(() => Settings.Now.AutoScan = !Settings.Now.AutoScan, false)); ShowSettings();
            var folder = new Pill("프로필 폴더", () => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(core.Folder) { UseShellExecute = true }); } catch (Exception) { core.Note("폴더를 열 수 없습니다.", true); } }, false, 38, "\uE838");
            var look = Group(Line("화면 모드", "다크, 라이트 또는 Windows 설정 따르기", mode), Line("배경", "유리 뒤에 보이는 배경", blur), Line("애니메이션", "움직임이 불편하면 줄일 수 있습니다", animation));
            online = new Toggle("키보드 정보 온라인 확인", () => Change(() => Settings.Now.Online = !Settings.Now.Online, false)); online.Set(now.Online);
            stay = new Toggle("백그라운드에서 계속 실행", () => Change(() => Settings.Now.Tray = !Settings.Now.Tray, false)); boot = new Toggle("Windows 시작 시 자동 실행", () => { if (!AutoStart.Set(!AutoStart.On)) core.Note("자동 실행을 바꾸지 못했습니다.", true); ShowSettings(); }); ShowSettings(); var add = new Pill("파일 선택", async () => { var f = new Microsoft.Win32.OpenFileDialog { Filter = "VIA JSON|*.json" }; if (f.ShowDialog(this) == true) await core.AddKeyboard(f.FileName); }, false, 38, "\uE710");
            var general = Group(Line("백그라운드에서 계속 실행", "창을 닫아도 꺼지지 않고 작업 표시줄 오른쪽 아이콘으로 남습니다", stay), Line("Windows 시작 시 자동 실행", "로그인하면 창을 띄우지 않고 아이콘으로 시작합니다", boot)); var devices = Group(Line("장치 자동 검색", "끄면 다시 검색 버튼으로만 찾습니다", auto), Line("키보드 정보 온라인 확인", "새 키보드의 제품 ID를 VIA(usevia.app)나 Keychron 서버로 보내 배열을 받습니다", online), Line("키보드 추가", "제조사가 제공하는 VIA용 JSON 파일을 고르거나 창에 끌어다 놓으세요", add));
            var reset = new Pill("설정 초기화", async () => { if (!await Ask("설정 초기화", "설정을 처음 상태로 되돌릴까요? 저장한 장치 프로필은 그대로 유지됩니다.", "초기화")) return; core.Note("설정을 초기화했습니다."); AutoStart.Set(false); Change(() => Settings.Now = new Settings(), true); }, false, 38, "\uE7A7");
            var scan = new Pill("연결 진단", () => Go("scan"), false, 38, "\uE9D9"); // only needed for problem reports, so it is not in the menu
            var about = Group(new UIElement[] { Hayen.Update.Repo == "" ? null : Line("Hayen " + Hayen.Update.Name(Hayen.Update.Current), "새 버전이 있으면 받아서 설치합니다", update = new Pill("업데이트 확인", Renew, false, 38, "\uE896")), Line("저장한 프로필", "장치 프로필이 저장된 폴더를 엽니다", folder), Line("문제 확인", "장치가 보이지 않을 때 인식된 연결을 확인합니다", scan), Line("처음 상태로", "저장한 장치 프로필은 그대로 유지됩니다", reset) }.Where(l => l != null).ToArray());
            settingBar = new Segments("설정", new[] { "화면", "테마", "언어", "일반", "장치", "정보" }, Pane) { Width = 690, Margin = new Thickness(3, 0, 3, 0) }; var bar = new Glass(24, .045, .55, 18) { Height = 48, HorizontalAlignment = HorizontalAlignment.Left }; bar.Children.Add(settingBar); g.Children.Add(bar);
            settingTaps.AddRange(settingBar.taps); panes.Clear(); panes.AddRange(new FrameworkElement[] { look, Looks(), Languages(), general, devices, about }); foreach (var p in panes) { p.Visibility = Visibility.Collapsed; g.Children.Add(p.Cell(0, 2)); }
            panes[pane].Visibility = Visibility.Visible; settingBar.Select(pane); parts["settings"] = new FrameworkElement[] { bar, panes[pane] }; if (update != null) settingTaps.Add(update);
            foreach (var s in new[] { mode, blur, animation }) settingTaps.AddRange(s.taps); settingTaps.Add(auto); settingTaps.Add(stay); settingTaps.Add(boot); settingTaps.Add(online); settingTaps.Add(add); settingTaps.Add(folder); settingTaps.Add(reset); settingTaps.Add(scan);
        }
        void Pane(int i)
        {
            if (i == pane) return; int dir = i > pane ? 1 : -1; panes[pane].Visibility = Visibility.Collapsed; pane = i; panes[i].Visibility = Visibility.Visible; settingBar.Select(i); parts["settings"] = new[] { parts["settings"][0], panes[i] }; Motion.Rise(panes[i], 0, 22 * dir);
        }
        Pill update;
        async void Renew()
        {
            var b = update; b.IsEnabled = false; core.Note("새 버전을 확인하는 중입니다.");
            try
            {
                var v = await System.Threading.Tasks.Task.Run(() => Hayen.Update.Look()); if (v == null) { core.Note("최신 버전을 사용하고 있습니다."); return; }
                core.Note(L.M("새 버전 {0}이 있습니다.", Hayen.Update.Name(v.Version))); if (!await Ask("업데이트", L.F("새 버전 {0}이 있습니다. 지금 버전은 {1}입니다. 받아서 설치하고 앱을 다시 시작할까요? 설정은 그대로 남습니다.", Hayen.Update.Name(v.Version), Hayen.Update.Name(Hayen.Update.Current)), "업데이트")) return;
                core.Note("새 버전을 받는 중입니다."); string exe = System.Reflection.Assembly.GetExecutingAssembly().Location, why = null; try { await System.Threading.Tasks.Task.Run(() => v.Install(exe)); } catch (Exception e) { why = e.Message; }
                if (why == null) { Door.Leave(); System.Diagnostics.Process.Start(exe, demo ? "--demo" : ""); Quit(); } else { core.Note(L.M("업데이트하지 못했습니다: {0}", why), true); if (await Ask("업데이트", "자동으로 업데이트하지 못했습니다. 다운로드 페이지에서 직접 받을까요?", "페이지 열기")) Web(Hayen.Update.Page); }
            }
            catch (Exception e) { core.Note(L.M("새 버전을 확인하지 못했습니다: {0}", e.Message), true); }
            finally { b.IsEnabled = true; }
        }
        readonly List<Sample> samples = new List<Sample>();
        /// <summary>Every look as a small picture. Picking one also picks dark or light, unless Windows decides and already agrees.</summary>
        Glass Looks()
        {
            var all = new StackPanel { Margin = new Thickness(22, 16, 22, 14) }; samples.Clear();
            foreach (bool light in new[] { false, true })
            {
                bool l = light; var set = l ? Skin.Light : Skin.Dark; all.Children.Add(Ui.Text(l ? "밝은 테마" : "어두운 테마", 13, .7, FontWeights.SemiBold).At(6, l ? 4 : 0, 0, 6)); var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 5 }; all.Children.Add(g);
                for (int i = 0; i < set.Length; i++) { int n = i; var s = new Sample(set[i], () => Change(() => { var now = Settings.Now; if (l) now.Light = n; else now.Dark = n; if (l != Theme.Light) now.Mode = l ? 1 : 0; }, true)); s.Select(set[i] == Theme.Look); samples.Add(s); settingTaps.Add(s); g.Children.Add(s.At(4, 0, 4, 9)); }
            }
            var box = new Glass(28, .045, .55, 28, true); box.Children.Add(all); return box;
        }
        Glass Languages()
        {
            var g = Ui.Cols("*", "10", "*", "10", "*"); for (int i = 0; i < 3; i++) g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(56) });
            for (int i = 0; i <= L.Ids.Length; i++) { int n = i; var p = new Pill(i == 0 ? "시스템" : L.Names[i - 1], () => Change(() => Settings.Now.Language = n, true), Settings.Now.Language == i, 46); settingTaps.Add(p); g.Children.Add(p.Cell(i % 3 * 2, i / 3)); }
            var box = new Glass(28, .045, .55, 28, true); box.Children.Add(Ui.Col(Ui.Text("앱에 표시되는 언어", 12.5, .64).At(2, 0, 0, 10), g).At(26, 18, 26, 14)); return box;
        }
        static Glass Group(params UIElement[] lines)
        {
            var g = new Glass(28, .045, .55, 28, true); var c = new StackPanel { Margin = new Thickness(26, 8, 22, 8) }; g.Children.Add(c);
            for (int i = 0; i < lines.Length; i++) { if (i > 0) c.Children.Add(new Border { Height = 1, Background = Ui.W(.09) }); c.Children.Add(lines[i]); } return g;
        }
        static Grid Line(string name, string note, FrameworkElement control)
        {
            var r = Ui.Cols("*", "Auto"); r.Height = 62; control.VerticalAlignment = VerticalAlignment.Center; if (control is Segments) control.Width = 372;
            var t = Ui.Col(Ui.Text(name, 14.5, 1, FontWeights.SemiBold), Ui.Text(note, 12.5, .64).At(0, 2)); t.VerticalAlignment = VerticalAlignment.Center; return r.Add(t, control.Cell(1));
        }
        void ShowSettings() { var n = Settings.Now; mode.Select(n.Mode); blur.Select(n.Blur); animation.Select(n.Calm ? 1 : 0); auto.Set(n.AutoScan); if (online != null) online.Set(n.Online); if (boot != null) { stay.Set(n.Tray); boot.Set(AutoStart.On); } }
        async void Change(Action edit, bool look)
        {
            bool wasAuto = Settings.Now.AutoScan, light = Theme.Light; var skin = Theme.Look; string lang = L.Now; int said = Settings.Now.Language, soft = Settings.Now.Blur; edit(); Settings.Apply(); ShowSettings(); Perch(); if (!Settings.Save()) core.Note("설정을 저장할 수 없습니다.", true);
            if (look && (light != Theme.Light || skin != Theme.Look || lang != L.Now || said != Settings.Now.Language || soft != Settings.Now.Blur)) Restyle();
            if (!wasAuto && Settings.Now.AutoScan) await core.Poll();
        }

        // ---- state to screen ----
        string shown = null; bool spinning;
        void Refresh()
        {
            if (!Motion.Instant && (core.Ms != null && core.Info.Kind + core.Info.Name != pageKind || core.Kb != null && core.Board.Kind != boardKind)) { quiet = true; Restyle(); return; } // both pages are laid out per model
            Shelve(); Light();
            if (here == "keyboard" && core.Kb != null) Ui.Swap(title, core.Def.Name);
            nav["keyboard"].IsEnabled = core.Kb != null; nav["mouse"].IsEnabled = core.Ms != null; refresh.IsEnabled = !core.Busy;
            if (here == "keyboard" && core.Kb == null || here == "mouse" && core.Ms == null) { Go("home"); return; }

            RefreshKeyboard();

            cell.Set(core.MsPower);
            var p = core.Draft; bool ms = core.Ms != null && !core.Busy, dirty = core.Dirty && core.MsTrusted; bool now = here != "mouse"; dpi.Set(p.DPI, now); slider.Set(p.DPI); presets.Select(Array.IndexOf(Preset, p.DPI)); force.IsEnabled = !info.Profiles || ms; hz.Select(Array.IndexOf(Rates, p.Polling)); lod.Select(p.LOD); motion.Set(p.Motion); hyper.Set(p.Hyper); snap.Set(p.Snap);
            bool own = ms && core.MsTrusted; foreach (var x in extras) x(p, own && !info.View); if (film != null) Screen(); foreach (var e in new UIElement[] { slider, less, more, presets, hz, lod, msLoad }) e.IsEnabled = own; reread.IsEnabled = ms; motion.IsEnabled = own && core.HasMotion; hyper.IsEnabled = own && core.HasHyper; snap.IsEnabled = own; if (!info.Readable) reread.IsEnabled = false; Rename(apply, info.View ? "공식 설정 열기" : core.MsTrusted ? "장비에 적용" : "변경 허용"); apply.IsEnabled = ms && (!core.MsTrusted || dirty); msSave.IsEnabled = ms && !core.Dirty && !info.View;
            Ui.Swap(msState, dirty && !core.Unsent ? L.T("변경 사항 적용 대기") : (core.Ms != null && !core.MsTrusted ? L.T("보기 전용") + " · " : "") + core.MsStatus); if ((badge.Tag != null) != dirty) { badge.Tag = dirty ? "" : null; Motion.To(badge, OpacityProperty, dirty ? 1 : 0, .25); Motion.Scale(badge, dirty ? 1 : .8, .55, Motion.Bouncy); }
            DrawRows(); Say(core.Busy ? L.T("장치와 통신 중") : (string)core.Status, core.Bad && !core.Busy);
        }
        void Say(string s, bool bad)
        {
            s = L.T(s);
            Spin(core.Busy); toastIcon.Text = core.Busy ? "\uE72C" : bad ? "\uE7BA" : "\uE73E"; if (s == shown) return; bool first = shown == null; shown = s;
            var m = new TextBlock { Text = s, FontSize = 13, FontFamily = FontFamily }; m.Measure(new Size(2000, 100)); double w = Math.Min(860, Math.Ceiling(m.DesiredSize.Width) + 60);
            Ui.Swap(toast, s); if (first) pill.Width = w; Motion.To(pill, WidthProperty, w, .6, Motion.Soft, 0, pill.Width); // glass capsule stretches to fit
            if (bad) { var x = Motion.Rig(pill); Motion.To(x.T, TranslateTransform.XProperty, 0, .7, new Spring(.16, 30), 0, 12); }
        }
        readonly RotateTransform turning = new RotateTransform(); // one for the life of the window: a rebuilt page must not leave an old one turning unseen
        void Spin(bool on)
        {
            on &= !Motion.Reduced; toastIcon.RenderTransform = turning; toastIcon.RenderTransformOrigin = new Point(.5, .5); if (on == spinning) return; spinning = on;
            turning.BeginAnimation(RotateTransform.AngleProperty, on ? new System.Windows.Media.Animation.DoubleAnimation(0, 360, TimeSpan.FromSeconds(.9)) { RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever } : null);
        }

        // ---- glass sheets ----
        Action<bool> answer; IInputElement focusBack;
        void Open(FrameworkElement body, double width)
        {
            asking = true; focusBack = Keyboard.FocusedElement; sheet.Children.Clear(); var dim = new Border { Background = Ui.W(0) }; ((SolidColorBrush)dim.Background).Color = Color.FromArgb(0, 0, 0, 0); Motion.Colour((SolidColorBrush)dim.Background, Color.FromArgb((byte)(Theme.Light ? 46 : 120), 0, 0, 0), .3); dim.MouseLeftButtonDown += (s, e) => { e.Handled = true; Shut(false); };
            var g = new Glass(32, .10, .85, 34, true) { Width = width, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; g.MouseLeftButtonDown += (s, e) => e.Handled = true; g.Children.Add(body); sheet.Add(dim, g); sheet.Visibility = Visibility.Visible; sheet.IsHitTestVisible = true;
            KeyboardNavigation.SetTabNavigation(sheet, KeyboardNavigationMode.Cycle); KeyboardNavigation.SetTabNavigation(content, KeyboardNavigationMode.None); content.IsHitTestVisible = false;
            Motion.To(g, OpacityProperty, 1, .2, null, 0, 0); Motion.Scale(g, 1, .6, Motion.Soft, 0, 1.14); // blurred once at half size, then kept as a picture: smooth, and nothing to redo per frame
            content.Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 15, RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance }; frosted.CacheMode = new BitmapCache(.5); Backdrop.Look(0, 0); Motion.To(content, OpacityProperty, .8, .25);
        }
        void Shut(bool yes)
        {
            if (!asking) return; asking = false; sheet.IsHitTestVisible = false; content.IsHitTestVisible = true; KeyboardNavigation.SetTabNavigation(content, KeyboardNavigationMode.Continue);
            var g = sheet.Children[1]; Motion.To(g, OpacityProperty, 0, .16); Motion.Scale(g, .93, .2); Motion.Colour((SolidColorBrush)((Border)sheet.Children[0]).Background, Color.FromArgb(0, 0, 0, 0), .25);
            content.Effect = null; frosted.CacheMode = null; content.BeginAnimation(OpacityProperty, null); content.Opacity = 1; After(.25, () => { if (!asking) { ((Glass)g).Children.Clear(); sheet.Children.Clear(); sheet.Visibility = Visibility.Collapsed; } });
            if (focusBack != null) focusBack.Focus(); var a = answer; answer = null; if (a != null) a(yes); if (restyle) { restyle = false; After(.32, Restyle); }
        }
        Task<bool> Ask(string head, string body, string ok)
        {
            if (asking) return Task.FromResult(false); var done = new TaskCompletionSource<bool>(); var h = Ui.Text(head, 20, 1, FontWeights.SemiBold); var t = Ui.Text(body, 14, .78); t.TextWrapping = TextWrapping.Wrap; t.LineHeight = 22;
            var yes = new Pill(ok, () => Shut(true), true, 46); var no = new Pill("취소", () => Shut(false), false, 46); var g = Ui.Cols("*", "12", "*").At(0, 24); g.Add(no, yes.Cell(2)); Open(Ui.Col(h, t.At(0, 10), g).At(28, 26, 28, 26), 420); answer = r => done.TrySetResult(r); yes.Focus(); return done.Task;
        }
        FrameworkElement keyList; readonly Dictionary<int, KeyCap> keyPicks = new Dictionary<int, KeyCap>();
        FrameworkElement KeyList() // built once while idle: a hundred buttons are too slow to create mid-animation
        {
            if (keyList != null) return keyList; keyPicks.Clear(); var wrap = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
            foreach (var c in Codes.Names) { int code = c.Key; var k = new KeyCap(c.Value, Math.Max(44, c.Value.Length * 7.6 + 24), 40) { Margin = new Thickness(3) }; k.Click += (s, e) => { core.SetTarget(code); Shut(true); }; keyPicks[code] = k; wrap.Children.Add(k); }
            keyList = Ui.Col(Ui.Text("바꿀 키", 20, 1, FontWeights.SemiBold).At(4, 0, 0, 16), wrap).At(26, 24, 26, 26); keyList.Measure(new Size(680, 700)); return keyList;
        }
        void Palette()
        {
            if (asking) return; var body = KeyList(); var from = body.Parent as Panel; if (from != null) from.Children.Remove(body); foreach (var k in keyPicks) k.Value.Select(k.Key == core.Target);
            Open(body, 680); keyPicks[core.Target].Focus();
        }
        protected override void OnPreviewKeyDown(KeyEventArgs e) { if (splash != null && e.Key != System.Windows.Input.Key.System) e.Handled = true; if (e.Key == System.Windows.Input.Key.Escape && asking) { Shut(false); e.Handled = true; } base.OnPreviewKeyDown(e); }
        void Web(string url) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception) { core.Note("링크를 열 수 없습니다.", true); } }
    }

    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            bool quiet = args.Contains(AutoStart.Quiet), made = args.Any(a => a.StartsWith("--demo")); if (!args.Any(a => a.StartsWith("--bench=")) && !Door.Enter(made ? "Hayen.demo" : "Hayen.open", quiet)) return;
            Hayen.Update.Tidy(System.Reflection.Assembly.GetExecutingAssembly().Location);
            foreach (var a in args) { if (a.StartsWith("--bench=")) Bench.File = a.Substring(8); if (a.StartsWith("--off=")) foreach (var x in a.Substring(6).Split(',')) Bench.Off.Add(x); }
            string kind = args.FirstOrDefault(a => a.StartsWith("--demo")); bool demo = kind != null; var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            app.DispatcherUnhandledException += (s, e) => { MessageBox.Show(e.Exception.Message, "Hayen error"); e.Handled = true; };
            string dir = demo ? System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Hayen-demo") : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Hayen");
            if (!demo) Core.BringOver(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(dir), "PrismStudio"), dir);
            var sim = Demo.Simulated(kind, (s, go) => MainWindow.After(s, go));
            var core = new Core(demo ? (IBus)sim : new HidBus(), dir); core.Catalog.Online = () => Settings.Now.Online; Settings.Load(dir); if (Bench.File != null) Settings.Now = new Settings(); AutoStart.Pretend = demo; AutoStart.Mend();
            var win = new MainWindow(core, demo); app.MainWindow = win; app.SessionEnding += (s, e) => win.SignOut(); Door.Heard(() => win.Dispatcher.BeginInvoke(new Action(win.Reveal))); if (quiet) win.Quiet(); else win.Reveal(); app.Run();
        }
    }
}
