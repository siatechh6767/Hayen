using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Hayen
{
    /// <summary>
    /// A short looping drawing that shows what a mouse setting does. Everything is drawn from the time alone, so there is no film to ship,
    /// and it follows the chosen value: a higher lift-off keeps the beam on longer, a longer debounce answers later.
    /// </summary>
    public class Scene : FrameworkElement
    {
        const double W = 210, H = 190, Ground = 150; string key; double level; bool ticking; double t;
        static readonly Geometry Body = Shape("M-50,0 C-57,-14 -50,-35 -26,-42 C-6,-48 22,-41 38,-25 C49,-14 54,-6 52,0 Z"), Plate = Shape("M4,-45.5 C22,-42 41,-28 52,-9"), Arrow = Shape("M0,0 L0,14 L3.6,10.8 L6.4,17 L8.8,16 L6.1,10 L11,10 Z"), Moon = Shape("M6,-7 A8,8 0 1 0 7,5 A6.5,6.5 0 0 1 6,-7 Z");
        static Geometry Shape(string s) { var g = Geometry.Parse(s); g.Freeze(); return g; }
        /// <summary>What each setting is shown with. Several settings share a picture where they do the same kind of thing.</summary>
        static readonly Dictionary<string, Action<Scene, DrawingContext>> Films = new Dictionary<string, Action<Scene, DrawingContext>>
        {
            { "lod", (s, d) => s.Lift(d) }, { "slam", (s, d) => s.Slam(d) }, { "dpi", (s, d) => s.Speed(d) }, { "hz", (s, d) => s.Dots(d) }, { "mode", (s, d) => s.Dots(d) }, { "engine", (s, d) => s.Dots(d) }, { "perf", (s, d) => s.Dots(d) }, { "comp", (s, d) => s.Dots(d) }, { "turbo", (s, d) => s.Dots(d) }, { "hyper", (s, d) => s.Dots(d) },
            { "motion", (s, d) => s.Sync(d) }, { "ripple", (s, d) => s.Line(d, false) }, { "jitter", (s, d) => s.Line(d, false) }, { "snap", (s, d) => s.Line(d, true) }, { "angle", (s, d) => s.Turn(d) }, { "glass", (s, d) => s.Glassy(d) }, { "range", (s, d) => s.Far(d) }, { "liftup", (s, d) => s.Lift(d) }, { "liftdn", (s, d) => s.Lift(d) }, { "accel", (s, d) => s.Quick(d) }, { "low", (s, d) => s.Cell(d) }, { "led", (s, d) => s.Lamps(d) },
            { "debounce", (s, d) => s.Bounce(d, true) }, { "release", (s, d) => s.Bounce(d, false) }, { "click", (s, d) => s.Bounce(d, true) }, { "switch", (s, d) => s.Press(d, 0) }, { "sleep", (s, d) => s.Rest(d) }, { "deep", (s, d) => s.Rest(d) },
            { "act", (s, d) => s.Press(d, 0) }, { "rt", (s, d) => s.Press(d, 1) }, { "rel", (s, d) => s.Press(d, 2) }, { "hap", (s, d) => s.Press(d, 3) },
        };
        /// <summary>Left and right share a picture.</summary>
        static string Film(string k)
        {
            if (k.StartsWith("led")) return "led"; if (k.EndsWith("L") || k.EndsWith("R")) k = k.Substring(0, k.Length - 1); return k == "actmm" ? "act" : k == "rapid" || k == "rtum" ? "rt" : k;
        }
        public static bool Has(string k) { return k != null && Films.ContainsKey(Film(k)); }
        public Scene() { Width = W; Height = H; IsHitTestVisible = false; Opacity = 0; IsVisibleChanged += (s, e) => Tick(); Loaded += (s, e) => { var w = Window.GetWindow(this); if (w == null || w == home) return; home = w; w.Activated += (a, b) => Tick(); w.Deactivated += (a, b) => Tick(); }; }
        Window home; System.Windows.Threading.DispatcherTimer clock; readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch(); /* runs only while the app is in front, so it costs a game nothing */
        public bool Playing { get { return key != null; } }

        /// <summary>level: the chosen value from 0 (lowest) to 1 (highest).</summary>
        public void Show(string k, double lv)
        {
            k = Has(k) ? Film(k) : null; if (k == key && Math.Abs(lv - level) < .001) return; if (k != null) { if (k != key) watch.Reset(); level = Math.Max(0, Math.Min(1, lv)); } if (k != null && key == null && !Motion.Reduced) Motion.Scale(this, 1, .6, Motion.Soft, 0, .92);
            key = k; Motion.To(this, OpacityProperty, k == null ? 0 : 1, .3); Tick(); InvalidateVisual();
        }
        void Tick()
        {
            bool on = IsVisible && key != null && !Motion.Reduced && (home == null || home.IsActive); if (on) watch.Start(); else watch.Stop(); if (on == ticking) return; ticking = on;
            if (clock == null) { clock = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(30) }; clock.Tick += (s, e) => { t = watch.Elapsed.TotalSeconds; InvalidateVisual(); }; } clock.IsEnabled = on;
        }
        protected override void OnRender(DrawingContext d) { if (key == null) return; if (Motion.Reduced) t = Still; Films[key](this, d); }
        /// <summary>The moment that says most, for people who have animations switched off.</summary>
        double Still { get { return key == "lod" ? 1.75 : key == "slam" ? 3.75 : 1.4; } }

        // ---- brushes and small helpers ----
        static Brush B(double a) { var b = Ui.S(Theme.Ink(Math.Max(0, Math.Min(1, a)))); b.Freeze(); return b; }
        static Pen P(double a, double w, bool dash = false) { var p = new Pen(B(a), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round, DashCap = PenLineCap.Round }; if (dash) p.DashStyle = new DashStyle(new double[] { 1, 3.5 }, 0); p.Freeze(); return p; }
        static double Ease(double x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }
        /// <summary>0 before a, 1 after b, smooth in between.</summary>
        static double Go(double now, double a, double b) { return Ease((now - a) / (b - a)); }
        static double Mix(double a, double b, double k) { return a + (b - a) * k; }
        static Point At(double x, double y) { return new Point(x, y); }
        static void Put(DrawingContext d, Geometry g, Brush fill, Pen pen, double x, double y, double scale = 1) { d.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, y)); d.DrawGeometry(fill, pen, g); d.Pop(); }
        /// <summary>Wheel and side buttons, in the colour of the look.</summary>
        static Brush Accent(Color plain) { return new SolidColorBrush(Theme.Look.Plain ? plain : Theme.Solid); }
        static Brush Shell()
        {
            var b = new LinearGradientBrush(Color.FromRgb(0xFA, 0xFA, 0xFB), Theme.Light ? Color.FromRgb(0xB4, 0xB5, 0xB9) : Color.FromRgb(0x8C, 0x8D, 0x92), 90); b.Freeze(); return b;
        }
        /// <summary>The mouse from its side, its front to the right. x is its middle and y its underside.</summary>
        static void SideView(DrawingContext d, double x, double y, double press = 0, double tilt = 0, double dim = 1)
        {
            d.PushTransform(new TranslateTransform(x, y)); d.PushTransform(new RotateTransform(tilt)); d.PushOpacity(dim); var dark = new Pen(new SolidColorBrush(Color.FromArgb(150, 30, 30, 34)), 1.4); var soft = new SolidColorBrush(Color.FromArgb(190, 34, 34, 38)); var accent = Accent(Color.FromArgb(190, 34, 34, 38));
            d.DrawRoundedRectangle(soft, null, new Rect(-40, -.5, 20, 3), 1.5, 1.5); d.DrawRoundedRectangle(soft, null, new Rect(24, -.5, 18, 3), 1.5, 1.5); d.DrawEllipse(accent, null, At(29, -34), 9, 9); d.DrawGeometry(Shell(), P(.3, 1), Body);
            d.PushTransform(new RotateTransform(press * 4, 4, -45)); d.DrawGeometry(null, new Pen(Brushes.White, 4.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Plate); d.Pop(); d.DrawGeometry(null, dark, Plate.Clone()); d.DrawLine(new Pen(accent, 4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, At(-16, -26), At(-6, -26)); d.DrawLine(new Pen(accent, 4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, At(2, -25), At(11, -23)); d.Pop(); d.Pop(); d.Pop();
        }
        /// <summary>The mouse from above.</summary>
        static void TopView(DrawingContext d, double x, double y, double turn = 0, double scale = 1, double press = 0)
        {
            d.PushTransform(new TranslateTransform(x, y)); d.PushTransform(new RotateTransform(turn)); d.PushTransform(new ScaleTransform(scale, scale)); var line = new Pen(new SolidColorBrush(Color.FromArgb(140, 30, 30, 34)), 1.2);
            d.DrawRoundedRectangle(Shell(), P(.3, 1), new Rect(-21, -37, 42, 74), 20, 22); if (press > 0) { d.PushClip(new RectangleGeometry(new Rect(-21, -37, 21, 32))); d.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)(press * 90), 20, 20, 24)), null, new Rect(-21, -37, 42, 74), 20, 22); d.Pop(); }
            d.DrawLine(line, At(0, -37), At(0, -5)); d.DrawLine(line, At(-20, -5), At(20, -5)); d.DrawRoundedRectangle(Accent(Color.FromRgb(40, 40, 44)), null, new Rect(-3, -27, 6, 14), 3, 3); d.Pop(); d.Pop(); d.Pop();
        }
        static void Floor(DrawingContext d, double y = Ground + 3) { d.DrawLine(P(.35, 2), At(14, y), At(W - 14, y)); }
        /// <summary>A little screen with a pointer on it. x from 0 to 1.</summary>
        static void Screen(DrawingContext d, double x, double lit, double yy = .5)
        {
            var r = new Rect(48, 2, 114, 58); d.DrawRoundedRectangle(B(.06), P(.32, 1.4), r, 9, 9); d.PushClip(new RectangleGeometry(r, 9, 9)); Put(d, Arrow, B(Mix(.35, 1, lit)), null, Mix(r.Left + 10, r.Right - 22, x), r.Top + 4 + yy * 32); d.Pop();
        }
        static void Ring(DrawingContext d, double x, double y, double k, double a = 1) { if (k > 0 && k < 1) d.DrawEllipse(null, P((1 - k) * a, 2), At(x, y), 5 + k * 20, 5 + k * 20); }
        static void Mark(DrawingContext d, double x, double y, bool good, double a) { if (a <= 0) return; var p = P(a, 2.6); if (good) { d.DrawLine(p, At(x - 6, y), At(x - 1.5, y + 5)); d.DrawLine(p, At(x - 1.5, y + 5), At(x + 7, y - 5)); } else { d.DrawLine(p, At(x - 5, y - 5), At(x + 5, y + 5)); d.DrawLine(p, At(x + 5, y - 5), At(x - 5, y + 5)); } }

        // ---- the scenes ----
        /// <summary>Lift-off: slide, lift, carry back. The pointer follows only while the floor is within reach of the sensor.</summary>
        void Lift(DrawingContext d)
        {
            double n = t % 4.4, reach = Mix(8, 24, level), up = 34 * (Go(n, 1.3, 2.1) - Go(n, 3.0, 3.8)), x = 40 * Go(n, .2, 1.2) - 40 * Go(n, 2.0, 3.1); bool sees = up < reach;
            // where the pointer is: it gains the slide, and loses only what happens within reach
            double loss = 0; for (double q = 1.3; q < Math.Min(n, 3.9); q += .02) { double h = 34 * (Go(q, 1.3, 2.1) - Go(q, 3.0, 3.8)); if (h < reach) loss += 40 * (Go(q + .02, 2.0, 3.1) - Go(q, 2.0, 3.1)); }
            double at = 40 * Go(n, .2, 1.2) - loss, back = Go(n, 4.1, 4.4); Screen(d, Mix(.2 + at / 40 * .6, .2, back), sees ? 1 : 0); Floor(d); double mx = 88 + x, my = Ground - up;
            d.DrawLine(P(.6, 1.6, true), At(20, Ground - reach), At(W - 20, Ground - reach)); d.DrawLine(P(.6, 1.6), At(20, Ground - reach + 3), At(20, Ground - 1));
            if (sees) { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(At(mx - 3, my), true, true); c.LineTo(At(mx + 3, my), false, false); c.LineTo(At(mx + 8, Ground + 2), false, false); c.LineTo(At(mx - 8, Ground + 2), false, false); } d.DrawGeometry(B(.75), null, g); d.DrawEllipse(B(.95), null, At(mx, Ground + 3), 9, 2.4); }
            SideView(d, mx, my); if (!sees) Mark(d, mx, my + 12, false, .8);
        }
        /// <summary>Slam click: the first landing is unfiltered and clicks by itself, the second is caught.</summary>
        void Slam(DrawingContext d)
        {
            double n = t % 5.2; bool guard = n >= 2.6; double m = n % 2.6, up = m < 1.1 ? 44 * Go(m, .15, .95) : 44 * Math.Max(0, 1 - Math.Pow((m - 1.1) / .16, 2)), hit = (m - 1.26) / .55, shake = hit > 0 && hit < 1 ? Math.Sin(hit * 26) * (1 - hit) * 2.2 : 0;
            Floor(d); double y = Ground - up, x = 100; if (hit > 0 && hit < 1) { var p = P(1 - hit, 2); foreach (int s in new[] { -1, 1 }) { d.DrawLine(p, At(x + s * (60 + hit * 16), Ground - 4), At(x + s * (70 + hit * 20), Ground - 9 - hit * 5)); d.DrawLine(p, At(x + s * (62 + hit * 16), Ground - 14), At(x + s * (69 + hit * 18), Ground - 23 - hit * 7)); } }
            bool wrong = !guard && hit > 0; SideView(d, x, y + shake, wrong ? Math.Max(0, 1 - hit) : 0, up / 44 * -5); double bx = x + 36, by = y - 36;
            if (guard) { double a = Mix(.45, 1, hit > 0 && hit < 1 ? 1 - hit : 0), r = 26; d.DrawGeometry(null, P(a, Mix(2, 5, level)), Arc(bx - 4, by + 6, r, -100, 10)); }
            if (wrong) Ring(d, bx, by, hit * .8); double show = m > 1.26 ? Go(m, 1.3, 1.5) * (1 - Go(m, 2.35, 2.6)) : 0; var top = At(105, 28); if (show > 0) { d.DrawRoundedRectangle(B(guard ? .12 * show : .95 * show), P(.4 * show, 1.2), new Rect(top.X - 21, top.Y - 15, 42, 30), 15, 15); if (guard) Mark(d, top.X, top.Y, true, show); else { d.PushOpacity(show); Put(d, Arrow, Ui.S(Theme.OnSolid), null, top.X - 5, top.Y - 8); d.Pop(); Ring(d, top.X, top.Y, hit, 1); } }
        }
        static Geometry Arc(double x, double y, double r, double from, double to)
        {
            var g = new StreamGeometry(); double a = from * Math.PI / 180, b = to * Math.PI / 180; using (var c = g.Open()) { c.BeginFigure(At(x + r * Math.Cos(a), y + r * Math.Sin(a)), false, false); c.ArcTo(At(x + r * Math.Cos(b), y + r * Math.Sin(b)), new Size(r, r), 0, to - from > 180, SweepDirection.Clockwise, true, false); } g.Freeze(); return g;
        }
        /// <summary>DPI: the same hand movement, a longer or shorter way on the screen.</summary>
        void Speed(DrawingContext d)
        {
            double n = t % 3.2, k = Go(n, .3, 1.3) - Go(n, 1.8, 2.8), far = Mix(.12, 1, level); Screen(d, Mix(.5 - far / 2, .5 + far / 2, k), 1); d.DrawLine(P(.3, 1.6, true), At(80, 178), At(130, 178)); TopView(d, Mix(85, 125, k), 130, 0, .92);
        }
        /// <summary>How often the movement is read: more dots on the same path.</summary>
        void Dots(DrawingContext d)
        {
            double n = t % 3, k = Go(n, .2, 2.3), fade = 1 - Go(n, 2.6, 3); int count = (int)Math.Round(Mix(9, 46, level)); Func<double, Point> path = q => At(24 + q * 158, 56 - Math.Sin(q * Math.PI * 1.5) * 38);
            for (int i = 0; i <= count; i++) { double q = i / (double)count; if (q > k) break; double r = Mix(3.4, 1.9, level); d.DrawEllipse(B(Mix(.35, .95, 1 - Math.Min(1, (k - q) * 1.6)) * fade), null, path(q), r, r); }
            double held = Math.Floor(k * count) / count; var at = path(held); d.PushOpacity(fade); Put(d, Arrow, B(1), null, at.X + 2, at.Y + 2, 1.25); d.Pop();
            TopView(d, 24 + k * 158, 130, 90, .5);
            // the reading beat below
            for (int i = 0; i < 36; i++) { double x = 18 + i * 5; int every = level > .75 ? 1 : level > .45 ? 2 : level > .2 ? 3 : 4; bool on = i % every == 0; double pulse = Math.Max(0, 1 - Math.Abs(t * 14 % 36 - i) / 5); d.DrawLine(P(on ? .4 + pulse * .6 : .1, 2), At(x, 172), At(x, on ? 158 - pulse * 5 : 168)); }
        }
        /// <summary>Motion Sync: sensor readings and computer polls drift apart, or fall together.</summary>
        void Sync(DrawingContext d)
        {
            bool on = level > .5; double shift = t * 26 % 34; d.PushClip(new RectangleGeometry(new Rect(14, 0, W - 28, H)));
            for (int i = -1; i < 8; i++)
            {
                double pc = 20 + i * 34 + shift, s = on ? pc : pc - 7 - 9 * Math.Sin(i * 2.4 + Math.Floor(t * 26 / 34) * -2.4); d.DrawLine(P(on ? .75 : .3, 1.6), At(s, 64), At(pc, 126)); d.DrawEllipse(B(.95), null, At(s, 58), 5.5, 5.5); d.DrawRoundedRectangle(B(.95), null, new Rect(pc - 5, 127, 10, 10), 3, 3);
            }
            d.Pop(); d.DrawLine(P(.25, 1.5), At(14, 58), At(W - 14, 58)); d.DrawLine(P(.25, 1.5), At(14, 132), At(W - 14, 132)); TopView(d, 105, 24, 90, .42); d.DrawRoundedRectangle(null, P(.6, 1.6), new Rect(90, 152, 30, 20), 4, 4); d.DrawLine(P(.6, 1.6), At(98, 178), At(112, 178));
        }
        /// <summary>A shaky hand above, what reaches the screen below: untouched, smoothed or straightened.</summary>
        void Line(DrawingContext d, bool straight)
        {
            double n = t % 3.4, k = Go(n, .2, 2.5), fade = 1 - Go(n, 3, 3.4); bool on = level > .25; Func<double, double> hand = q => straight ? Math.Sin(q * 5.5) * 7 : Math.Sin(q * 46) * 3.2 + Math.Sin(q * 71) * 2.6;
            Func<double, double> seen = q => on ? straight ? 0 : Math.Sin(q * 6) * 1.2 : hand(q); d.PushOpacity(fade); Trace(d, k, q => At(26 + q * 158, 62 + hand(q)), P(.38, 2.2)); TopView(d, 26 + k * 158, 62 + hand(k), 90, .5); Trace(d, k, q => At(26 + q * 158, 140 + seen(q)), P(1, 2.8)); Put(d, Arrow, B(1), null, 27 + k * 158, 141 + seen(k), 1.3); d.Pop();
        }
        static void Trace(DrawingContext d, double upTo, Func<double, Point> f, Pen p)
        {
            if (upTo <= 0) return; var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(f(0), false, false); int n = (int)(upTo * 120); for (int i = 1; i <= n; i++) c.LineTo(f(i / 120.0), true, true); } g.Freeze(); d.DrawGeometry(null, p, g);
        }
        /// <summary>Sensor angle: a turned hand, a level pointer.</summary>
        void Turn(DrawingContext d)
        {
            double n = t % 3.6, k = Go(n, .4, 1.4) - Go(n, 2, 3), turn = Mix(-26, 26, level), a = turn * Math.PI / 180; Screen(d, k, 1); double dx = Math.Cos(a) * 44, dy = Math.Sin(a) * 44; var from = At(105 - dx, 126 - dy); d.DrawLine(P(.25, 1.6, true), At(105 - 60, 126), At(105 + 60, 126)); d.DrawLine(P(.7, 2), from, At(105 + dx, 126 + dy)); TopView(d, from.X + dx * 2 * k, from.Y + dy * 2 * k, turn, .72);
        }
        /// <summary>Dynamic sensitivity: the same stretch of desk, first slowly and then fast.</summary>
        void Quick(DrawingContext d)
        {
            double n = t % 4.6; bool fast = n >= 2.6; double k = fast ? Go(n, 2.8, 3.15) - Go(n, 4.2, 4.6) : Go(n, .2, 1.7) - Go(n, 2.1, 2.6), far = fast && level > .1 ? 1 : .5; Screen(d, .05 + k * far * .9, 1); Floor(d); double x = 62 + k * 74;
            if (fast && n < 3.5) for (int i = 0; i < 3; i++) d.DrawLine(P(.7 * (1 - Go(n, 3.1, 3.5)) * Go(n, 2.8, 2.9), 2), At(x - 58 - i * 5, Ground - 10 - i * 11), At(x - 76 - i * 5, Ground - 10 - i * 11)); d.PushTransform(new ScaleTransform(.72, .72, x, Ground)); SideView(d, x, Ground); d.Pop();
        }
        /// <summary>The cell runs down; below the chosen mark the mouse starts to save.</summary>
        void Cell(DrawingContext d)
        {
            double n = t % 5, left = 1 - Go(n, .3, 3.6) * .97, mark = Mix(.05, 1, level); bool low = left <= mark; var r = new Rect(50, 26, 104, 40); d.DrawRoundedRectangle(null, P(.75, 2.2), r, 11, 11); d.DrawRoundedRectangle(B(.75), null, new Rect(158, 38, 5, 16), 2.5, 2.5);
            d.DrawRoundedRectangle(B(low ? .4 : .95), null, new Rect(55, 31, Math.Max(6, 94 * left), 30), 7, 7); double q = 55 + 94 * mark; d.DrawLine(P(.9, 1.8, true), At(q, 18), At(q, 74)); Floor(d); SideView(d, 105, Ground, 0, 0, low ? .45 : 1);
        }
        /// <summary>The receiver and its three lights.</summary>
        void Lamps(DrawingContext d)
        {
            d.DrawLine(P(.45, 4), At(105, 40), At(105, 62)); d.DrawRoundedRectangle(B(.1), P(.7, 2), new Rect(42, 62, 126, 66), 20, 20); int show = (int)Math.Round(level * 4);
            for (int i = 0; i < 3; i++) { double a = show == 0 ? .14 : show == 1 ? (t * .7 % 1.6 > i * .4 ? .95 : .2) : show == 2 ? .35 + .6 * Math.Abs(Math.Sin(t * 2.2 - i * .7)) : show == 3 ? (t * 5 + i) % 3 < 1.2 ? .95 : .2 : (int)(t * .9) % 3 == i ? .95 : .2; var c = At(73 + i * 32, 95); if (a > .5) d.DrawEllipse(B(a * .2), null, c, 15, 15); d.DrawEllipse(B(a), null, c, 7.5, 7.5); }
        }
        /// <summary>Glass: the beam passes through until the mode finds the surface.</summary>
        void Glassy(DrawingContext d)
        {
            bool on = level > .5; double x = 100 + Math.Sin(t * 1.5) * 24; Screen(d, on ? .5 + Math.Sin(t * 1.5) * .4 : .5 + Math.Sin(Math.Floor(t * 5) * 2.7) * .04, on ? 1 : 0); var r = new Rect(14, 134, W - 28, 15); d.DrawRoundedRectangle(B(.1), P(.45, 1.3), r, 5, 5);
            for (int i = 0; i < 3; i++) { double q = 46 + i * 52 + t * 9 % 20; d.DrawLine(P(.35, 1.6), At(q, 146), At(q + 7, 137)); } d.DrawLine(P(on ? .95 : .3, on ? 3 : 2, !on), At(x, 134), At(x, on ? 141 : 182)); if (on) { d.DrawEllipse(B(.95), null, At(x, 142), 8, 2.4); double k = t * 1.2 % 1; d.DrawEllipse(null, P(1 - k, 1.4), At(x, 142), 8 + k * 14, 2.4 + k * 3); } SideView(d, x, 131);
        }
        /// <summary>Range: waves to a receiver far away.</summary>
        void Far(DrawingContext d)
        {
            bool on = level > .5; d.PushTransform(new ScaleTransform(.72, .72, 58, Ground)); SideView(d, 58, Ground); d.Pop(); Floor(d); d.DrawRoundedRectangle(B(.95), null, new Rect(178, 128, 9, 22), 3, 3); double got = 0;
            for (int i = 0; i < 4; i++) { double k = (t * .55 + i / 4.0) % 1, r = 14 + k * 104, a = on ? 1 - k * .45 : Math.Max(0, 1 - k * 1.75); if (a > 0) d.DrawGeometry(null, P(a * Math.Min(1, k * 6), on ? 2.8 : 2), Arc(76, 118, r, -34, 34)); if (on && k > .93) got = 1; } d.DrawEllipse(B(on ? .55 + .45 * got : .2), null, At(182.5, 116), 4, 4);
        }
        /// <summary>Debounce: the raw switch chatters, the click is reported once it has been quiet long enough.</summary>
        void Bounce(DrawingContext d, bool down)
        {
            const double Loop = 3.6; double n = t % Loop, late = Mix(.04, .75, level), press = .9, free = 2.35; bool held = n > press && n < free;
            Func<double, double, bool> chatter = (q, edge) => q >= edge && q < edge + .34 && Math.Sin((q - edge) * 74) < -.1; Func<double, bool> raw = q => (q >= press && q < free) ? !chatter(q, press) : q >= free && chatter(q, free) && down == false; Func<double, bool> clean = q => down ? q >= press + late && q < free : q >= press && q < free + late;
            SideView(d, 92, 62, held ? 1 : 0); double fy = held ? 0 : -7; d.DrawRoundedRectangle(B(.85), null, new Rect(118, -8 + fy + 8, 11, 26), 5.5, 5.5); if (clean(n)) d.DrawEllipse(B(1), null, At(176, 34), 7, 7); d.DrawEllipse(null, P(.45, 1.6), At(176, 34), 10.5, 10.5);
            Action<double, Func<double, bool>, Pen> wave = (y, f, p) => { var g = new StreamGeometry(); using (var c = g.Open()) { bool was = f(0); c.BeginFigure(At(16, was ? y - 26 : y), false, false); for (int i = 1; i <= 356; i++) { double q = i / 100.0; if (q > n) break; bool v = f(q); double x = 16 + q / Loop * 178; if (v != was) { c.LineTo(At(x, was ? y - 26 : y), true, true); c.LineTo(At(x, v ? y - 26 : y), true, true); was = v; } else if (i % 12 == 0) c.LineTo(At(x, v ? y - 26 : y), true, true); } } g.Freeze(); d.DrawGeometry(null, p, g); };
            double edge0 = down ? press : free, xa = 16 + edge0 / Loop * 178, xb = xa + late / Loop * 178; if (n > edge0) d.DrawRectangle(B(.14), null, new Rect(At(xa, 84), At(Math.Min(xb, 16 + n / Loop * 178), 176))); wave(118, raw, P(.5, 1.8)); wave(172, clean, P(1, 2.6));
        }
        /// <summary>Sleep: the mouse dozes off after a while and wakes with the first move.</summary>
        void Rest(DrawingContext d)
        {
            double n = t % 6, doze = Go(n, Mix(.8, 2.4, level), Mix(1.4, 3, level)) - Go(n, 5, 5.2), x = 105 + Math.Sin(Math.Max(0, n - 5.05) * 13) * 9 * (n > 5.05 ? 1 - Go(n, 5.6, 6) : 0); Floor(d); SideView(d, x, Ground, 0, 0, Mix(1, .38, doze)); double ring = Math.Min(1, n / Mix(1.1, 2.7, level)), a = 1 - doze;
            if (n < 5 && a > .02) { d.DrawEllipse(null, P(.18 * a, 4), At(105, 48), 22, 22); d.DrawGeometry(null, P(a, 4), Arc(105, 48, 22, -90, -90 + 359 * ring)); }
            if (doze > .02) { d.PushOpacity(doze); Put(d, Moon, B(.95), null, 105, 48, 2); for (int i = 0; i < 3; i++) { double k = (t * .4 + i / 3.0) % 1, z = 4 + k * 4; double zx = 150 + k * 22 + Math.Sin(k * 6) * 3, zy = 92 - k * 58; var p = P(Math.Sin(k * Math.PI) * .9, 1.9); d.DrawLine(p, At(zx, zy), At(zx + z, zy)); d.DrawLine(p, At(zx + z, zy), At(zx, zy + z)); d.DrawLine(p, At(zx, zy + z), At(zx + z, zy + z)); } d.Pop(); }
        }
        /// <summary>Inside the button. 0: where it clicks; 1: rapid trigger; 2: where it lets go; 3: the buzz.</summary>
        void Press(DrawingContext d, int kind)
        {
            double n = t % 3.6, depth, line = 84 + Mix(10, 62, kind == 0 ? level : .35); bool on; const double Top = 84, Deep = 66;
            if (kind == 1)
            {
                double gap = Mix(.08, .3, level); depth = Go(n, .2, .8) * .85; for (int i = 0; i < 3; i++) depth += -(gap + .05) * Go(n, 1.0 + i * .6, 1.25 + i * .6) + (i < 2 ? (gap + .05) * Go(n, 1.3 + i * .6, 1.55 + i * .6) : 0); depth *= 1 - Go(n, 2.9, 3.4);
                on = n > .45 && !(n > 1.12 && n < 1.42 || n > 1.72 && n < 2.02 || n > 2.32); double yy = Top + depth * Deep; d.DrawRectangle(B(.13), null, new Rect(130, Math.Max(Top, Top + .85 * Deep - gap * Deep), 34, gap * Deep));
            }
            else { depth = Go(n, .2, 1.3) - Go(n, 2.0, 3.1); double y = Top + depth * Deep; bool going = n < 1.65; double off = line - Mix(3, 24, level); on = kind == 2 ? going ? y > line : y > off : y > line; if (kind == 2) d.DrawLine(P(.45, 1.8, true), At(34, off), At(176, off)); }
            double at = Top + depth * Deep, buzz = kind == 3 && on ? Math.Sin(t * 90) * Mix(0, 3.4, level) : 0; if (kind != 1) d.DrawLine(P(.95, 2), At(34, line), At(176, line));
            d.DrawRoundedRectangle(null, P(.3, 1.6), new Rect(52, Top - 6, 106, Deep + 32), 12, 12); // the housing
            d.PushTransform(new MatrixTransform(.42, 0, 0, .42, 34, 42)); SideView(d, 0, 0, on ? 1 : 0); d.Pop();
            d.PushTransform(new TranslateTransform(buzz, 0)); d.DrawRoundedRectangle(Shell(), P(.3, 1), new Rect(66, at - 12, 58, 14), 6, 6); d.DrawRoundedRectangle(B(.55), null, new Rect(91, at + 2, 8, 22), 3, 3); d.DrawRoundedRectangle(B(.85), null, new Rect(84, at - 58, 22, 44), 11, 11); d.Pop();
            var lamp = At(178, 30); d.DrawEllipse(null, P(.45, 1.8), lamp, 13, 13); if (on) { d.DrawEllipse(B(1), null, lamp, 9, 9); } if (kind == 3 && on) for (int i = 0; i < 2; i++) foreach (int s in new[] { -1, 1 }) d.DrawGeometry(null, P(Mix(.15, .9, level) * (i == 0 ? 1 : .5), 2), Arc(95 + buzz, at - 5, 40 + i * 9, s < 0 ? 160 : -20, s < 0 ? 200 : 20));
        }
    }
}
