using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace Hayen
{
    /// <summary>Draws the picture of a device: a keyboard with its real layout, or a generic mouse with the build of its model. Wheel and side buttons, or Esc and Enter, take the colour of the look.</summary>
    public static class Portrait
    {
        static readonly Dictionary<string, BitmapSource> made = new Dictionary<string, BitmapSource>(); static Skin worn;
        static BitmapSource Keep(string key, Func<BitmapSource> draw) { if (worn != Theme.Look) { made.Clear(); worn = Theme.Look; } BitmapSource b; if (!made.TryGetValue(key, out b)) made[key] = b = draw(); return b; }
        /// <summary>Full: the finished picture. Muted: the same with wheel, side buttons, Esc and Enter in grey. Line: only the inner lines, nothing filled.</summary>
        public enum Style { Full, Muted, Line }
        public static BitmapSource Of(Item x, Style s = Style.Full) { return x.Keyboard ? x.Def != null ? Keyboard(x.Def, s) : Keyboard(x.Name, s) : Mouse(x.Name, s); }
        /// <summary>The outer contour, and the size of the picture it belongs to in the same units.</summary>
        public static Geometry Contour(Item x, out Size size)
        {
            double w = 440, h = 820; Geometry g; if (x.Keyboard) { double u, v; if (x.Def != null) { u = x.Def.Units; v = x.Def.Height; } else { var k = Usual(Shapes.Size(x.Name)); u = k.Max(o => o.X + o.W); v = k.Max(o => o.Y + o.H); } w = u * U + 2 * Rim; h = v * U + 2 * Rim; g = new RectangleGeometry(new Rect(0, 0, w, h), 24, 24); } else g = Body(Shapes.Of(x.Name));
            double pad = w / 7; size = new Size(w + 2 * pad, h + 2 * pad); var p = g.GetFlattenedPathGeometry(.2, ToleranceType.Absolute); p = p.Clone(); p.Transform = new MatrixTransform(1, 0, 0, 1, pad, pad); var flat = p.GetFlattenedPathGeometry(); flat.Freeze(); return flat;
        }
        static bool muted;
        static BitmapSource Styled(string key, Style s, Func<bool, BitmapSource> draw) { if (s == Style.Muted && Theme.Look.Plain) s = Style.Full; return Keep(key + s, () => { muted = s == Style.Muted; try { return draw(s == Style.Line); } finally { muted = false; } }); }
        static Pen Ink(double strength, double thick) { var c = Theme.Light ? Grey(40) : Colors.White; c.A = Clip(strength * 255); var p = new Pen(new SolidColorBrush(c), thick) { LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }

        // ---- paint ----
        static byte Clip(double v) { return (byte)Math.Max(0, Math.Min(255, v)); }
        static Color Grey(double v) { return Color.FromRgb(Clip(v), Clip(v), Clip(v)); }
        static Brush Down(Color a, Color b) { var g = new LinearGradientBrush(a, b, 90); g.Freeze(); return g; }
        static Brush Down(double a, double b) { return Down(Grey(a), Grey(b)); }
        /// <summary>The shading of an accent: grey in the plain looks, otherwise the solid colour, which stands for the grey value mid.</summary>
        static Brush Accent(double a, double b, double mid) { if (muted || Theme.Look.Plain) return Down(a, b); var c = Theme.Solid; Func<double, Color> t = v => Color.FromRgb(Clip(c.R * v / mid), Clip(c.G * v / mid), Clip(c.B * v / mid)); return Down(t(a), t(b)); }
        /// <summary>A bitmap with a soft shadow in it, so that the app needs no live one.</summary>
        static BitmapSource Shot(double w, double h, bool line, Action<DrawingContext> draw)
        {
            double k = 560 / Math.Max(w, h), pad = w / 7; var v = new DrawingVisual(); if (!line) v.Effect = new DropShadowEffect { BlurRadius = pad * .75 * k, ShadowDepth = pad / 4 * k, Direction = 270, Opacity = .5, Color = Colors.Black, RenderingBias = RenderingBias.Performance };
            using (var d = v.RenderOpen()) { d.PushTransform(new MatrixTransform(k, 0, 0, k, pad * k, pad * k)); draw(d); d.Pop(); }
            var all = new ContainerVisual(); all.Children.Add(v); var b = new RenderTargetBitmap((int)((w + 2 * pad) * k), (int)((h + 2 * pad) * k), 96, 96, PixelFormats.Pbgra32); b.Render(all); b.Freeze(); return b;
        }

        // ---- keyboards ----
        const double U = 62.4, Rim = 32;
        static BitmapSource Keyboard(Definition f, Style s) { return Styled("k" + f.Id + string.Join(",", f.Keys.Select(k => k.X + ":" + k.Y + ":" + k.W)), s, line => Board(f.Keys, f.Units, f.Height, line)); }
        static BitmapSource Keyboard(string name, Style s) { int n = Shapes.Size(name); return Styled("n" + n, s, line => { var k = Usual(n); return Board(k, k.Max(x => x.X + x.W), k.Max(x => x.Y + x.H), line); }); }
        static BitmapSource Board(List<BoardKey> keys, double units, double height, bool line)
        {
            double w = units * U + 2 * Rim, h = height * U + 2 * Rim; var marked = Marked(keys);
            return Shot(w, h, line, d =>
            {
                if (line) { var thin = Ink(.34, 2.4); foreach (var k in keys) { if (k.R != 0) d.PushTransform(new RotateTransform(k.R, Rim + k.RX * U, Rim + k.RY * U)); d.DrawRoundedRectangle(null, thin, new Rect(Rim + k.X * U + 3, Rim + k.Y * U + 3, k.W * U - 6, k.H * U - 6), 7, 7); if (k.R != 0) d.Pop(); } return; }
                d.DrawRoundedRectangle(Down(238, 194), null, new Rect(0, 0, w, h), 24, 24); d.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), 2), new Rect(1, 1, w - 2, h - 2), 23, 23);
                foreach (var well in new[] { true, false }) foreach (var k in keys)
                {
                    double x = Rim + k.X * U, y = Rim + k.Y * U, kw = k.W * U, kh = k.H * U; if (k.R != 0) d.PushTransform(new RotateTransform(k.R, Rim + k.RX * U, Rim + k.RY * U));
                    if (well) d.DrawRoundedRectangle(new SolidColorBrush(Grey(27)), null, new Rect(x - 4, y - 4, kw + 8, kh + 8), 8, 8);
                    else
                    {
                        bool on = marked.Contains(k); d.DrawRoundedRectangle(on ? Accent(70, 38, 93) : Down(206, 164), null, new Rect(x + 2, y + 2, kw - 4, kh - 4), 6, 6);
                        d.DrawRoundedRectangle(on ? Accent(112, 74, 93) : Down(250, 228), null, new Rect(x + 8, y + 4, Math.Max(4, kw - 16), Math.Max(4, kh - 18)), 6, 6);
                    }
                    if (k.R != 0) d.Pop();
                }
            });
        }
        /// <summary>Esc and Enter, told by their places: layouts from makers do not name their keys.</summary>
        public static List<BoardKey> Marked(List<BoardKey> keys)
        {
            var l = new List<BoardKey>(); if (keys.Count == 0) return l; double top = keys.Min(k => k.Y); l.Add(keys.Where(k => k.Y < top + .3).OrderBy(k => k.X).First());
            var enter = keys.Where(k => k.R == 0 && k.X > 10.5 && k.X < 15.2 && (k.H > 1.4 && k.W < 2.6 || Math.Abs(k.W - 2.25) < .01 && !keys.Any(o => o != k && o.X > k.X && o.X < k.X + 1 && o.Y > k.Y && o.Y < k.Y + .5))).OrderBy(k => k.X).FirstOrDefault(); if (enter != null) l.Add(enter); return l;
        }
        /// <summary>A usual layout, by rows of key widths. A width after "_" is a gap and one after "|" is a key two rows high.</summary>
        static List<BoardKey> Usual(int n)
        {
            string ten = "1 1 1 1 1 1 1 1 1 1 1 1 1 2", q = "1.5 1 1 1 1 1 1 1 1 1 1 1 1 1.5", a = "1.75 1 1 1 1 1 1 1 1 1 1 1 2.25", z = "2.25 1 1 1 1 1 1 1 1 1 1", low = "1.25 1.25 1.25 6.25", four = low + " 1.25 1.25 1.25 1.25", f = "1 _1 1 1 1 1 _.5 1 1 1 1 _.5 1 1 1 1"; string[] r;
            if (n == 61) r = new[] { ten, q, a, z + " 2.75", four };
            else if (n == 68 || n == 82) { r = new[] { ten + " 1", q + " 1", a + " 1", z + " 1.75 1 1", low + " 1.25 1.25 _.5 1 1 1" }; if (n == 82) r = new[] { "1 _.25 1 1 1 1 _.25 1 1 1 1 _.25 1 1 1 1 _.25 1 1" }.Concat(r).ToArray(); }
            else if (n == 98) r = new[] { "1 _.5 1 1 1 1 _.25 1 1 1 1 _.25 1 1 1 1 1 _.25 1 1 1 1", ten + " _.25 1 1 1 1", q + " _.25 1 1 1 |1", a + " _.25 1 1 1", z + " 1.75 1 _.25 1 1 1 |1", low + " 1 1 1 1 1 _.25 1 1 1" };
            else { string nav = " _.25 1 1 1"; bool full = n == 104; r = new[] { f + nav, ten + nav + (full ? " _.25 1 1 1 1" : ""), q + nav + (full ? " _.25 1 1 1 |1" : ""), a + (full ? " _3.5 1 1 1" : ""), z + " 2.75 _1.25 1" + (full ? " _1.25 1 1 1 |1" : ""), four + nav + (full ? " _.25 2 1" : "") }; }
            var l = new List<BoardKey>(); for (int i = 0; i < r.Length; i++) { double x = 0, y = i + (n > 82 && i > 0 ? .25 : 0); foreach (var s in r[i].Split(' ')) { bool gap = s[0] == '_', tall = s[0] == '|'; double w = double.Parse(gap || tall ? s.Substring(1) : s, System.Globalization.CultureInfo.InvariantCulture); if (!gap) l.Add(new BoardKey { X = x, Y = y, W = w, H = tall ? 2 : 1 }); x += w; } } return l;
        }

        // ---- mice ----
        public static BitmapSource Mouse(string name, Style s = Style.Full) { var b = Shapes.Of(name); return Styled("m" + b, s, line => Draw(b, line)); }
        static Transform Fit(Shapes.Build b) { return (b & Shapes.Build.Small) != 0 ? new MatrixTransform(.9, 0, 0, .74, 22, 410 * .26) : Transform.Identity; }
        static Geometry Body(Shapes.Build b) { var g = Geometry.Parse((b & Shapes.Build.Ergo) != 0 ? "M206,8 C318,0 404,54 412,184 C420,316 396,400 420,556 C440,716 356,814 236,814 C112,814 14,742 10,604 C8,506 58,452 50,352 C44,268 18,212 34,128 C50,50 122,14 206,8 Z" : "M220,6 C330,6 416,60 418,190 C420,330 404,400 420,560 C436,720 330,814 220,814 C110,814 4,720 20,560 C36,400 20,330 22,190 C24,60 110,6 220,6 Z").Clone(); g.Transform = Fit(b); return g; }
        static BitmapSource Draw(Shapes.Build b, bool bare)
        {
            bool ergo = (b & Shapes.Build.Ergo) != 0, small = (b & Shapes.Build.Small) != 0, holes = (b & Shapes.Build.Holes) != 0, frame = (b & Shapes.Build.Frame) != 0; double sx = small ? .9 : 1, sy = small ? .74 : 1, ox = 220 * (1 - sx), oy = 410 * (1 - sy);
            var fit = Fit(b); Func<double, double> Y = y => y * sy + oy;
            var body = Body(b);
            double mid = ergo ? 222 : 220, edge = Y(frame ? 366 : 286), seam = Y(frame ? 434 : 376), wheel = small ? .86 : 1, wt = Y(104); string split = FormattableStr("M0,{0} C50,{1} 130,{2} {3},{2} C310,{2} 390,{1} 440,{0}", edge, frame ? edge + (seam - edge) * .7 : Y(370), seam, mid);
            return Shot(440, 820, bare, d =>
            {
                if (bare)
                {
                    var ink = Ink(.5, 4); var outside = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(-70, -70, 580, 960)), body); d.PushClip(outside);
                    foreach (var y in ergo ? new[] { 246.0, 372 } : new[] { 250.0, 400 }) { double x = ergo ? y < 300 ? 14 : 28 : 6; d.DrawEllipse(null, ink, new Point((x + 20) * sx + ox, Y(y + 62)), 20, 62 * sy); } d.Pop();
                    d.PushClip(body); if (frame) Struts(d, fit, ink); else if (holes) Pierce(d, body, seam + 34, ink); d.DrawLine(ink, new Point(mid, 0), new Point(mid, wt)); d.DrawLine(ink, new Point(mid, wt + 136 * wheel), new Point(mid, seam)); d.DrawGeometry(null, ink, Geometry.Parse(split)); d.Pop();
                    d.DrawRoundedRectangle(null, ink, new Rect(mid - 30, wt, 60, 136 * wheel), 28, 28); return;
                }
                foreach (var y in ergo ? new[] { 246.0, 372 } : new[] { 250.0, 400 }) { double x = ergo ? y < 300 ? 14 : 28 : 6; d.DrawEllipse(Accent(150, 120, 125), null, new Point((x + 20) * sx + ox, Y(y + 62)), 20, 62 * sy); }
                d.DrawGeometry(Down(242, 168), null, body); d.PushClip(body);
                d.DrawEllipse(new RadialGradientBrush(Color.FromArgb(90, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)), null, new Point(220, Y(430)), 180, 310 * sy);
                if (ergo) d.DrawEllipse(new RadialGradientBrush(Color.FromArgb(80, 40, 40, 46), Color.FromArgb(0, 40, 40, 46)), null, new Point(28 * sx + ox, Y(430)), 80, 150 * sy); // the hollow for the thumb
                if (frame) Struts(d, fit); else if (holes) Pierce(d, body, seam + 34);
                var line = new Pen(new SolidColorBrush(Grey(52)), 5) { LineJoin = PenLineJoin.Round }; d.DrawLine(line, new Point(mid, 0), new Point(mid, seam - 2));
                d.DrawGeometry(null, line, Geometry.Parse(split)); d.Pop();
                d.DrawRoundedRectangle(Down(26, 44), null, new Rect(mid - 30, wt, 60, 136 * wheel), 28, 28); d.DrawRoundedRectangle(Accent(92, 40, 62), null, new Rect(mid - 20, wt + 12, 40, 112 * wheel), 19, 19);
                var rib = new Pen(new SolidColorBrush(Color.FromArgb(120, 10, 10, 10)), 3); for (int i = 0; i < 8; i++) d.DrawLine(rib, new Point(mid - 17, wt + (26 + i * 12) * wheel), new Point(mid + 17, wt + (26 + i * 12) * wheel));
            });
        }
        static string FormattableStr(string s, params object[] a) { return string.Format(System.Globalization.CultureInfo.InvariantCulture, s, a); }
        /// <summary>Six-sided openings over the back of the shell, whole ones only, with a light lower edge where the wall shows.</summary>
        static void Pierce(DrawingContext d, Geometry body, double from, Pen only = null)
        {
            const double R = 21, dx = 47, dy = 41; var flat = body.GetWidenedPathGeometry(new Pen(Brushes.Black, 34)); var dark = Down(24, 40); var wall = new Pen(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), 2.5);
            for (int j = 0; from + j * dy < 800; j++) for (int i = -5; i <= 5; i++)
            {
                var c = new Point(220 + (i + (j % 2) * .5) * dx, from + R + j * dy); if (!body.FillContains(c) || flat.FillContains(c) || !Enumerable.Range(0, 6).All(k => body.FillContains(Corner(c, R + 13, k)))) continue;
                var g = new StreamGeometry(); using (var s = g.Open()) { s.BeginFigure(Corner(c, R, 0), true, true); s.PolyLineTo(Enumerable.Range(1, 5).Select(k => Corner(c, R, k)).ToList(), true, true); } g.Freeze(); if (only != null) { d.DrawGeometry(null, only, g); continue; }
                d.PushTransform(new TranslateTransform(0, 2)); d.DrawGeometry(null, wall, g); d.Pop(); d.DrawGeometry(dark, new Pen(dark, 4) { LineJoin = PenLineJoin.Round }, g);
            }
        }
        /// <summary>The openings of a shell made of struts, for the left half and the middle; the left ones are mirrored.</summary>
        static readonly string[] Side = { "46,304 82,364 40,346", "66,292 150,292 116,360 106,356", "178,292 210,292 210,402 142,388", "40,422 66,430 42,460", "90,440 134,450 160,540 140,574", "72,478 124,596 42,546", "38,570 114,624 48,644", "58,674 124,656 104,716", "62,706 96,748 82,744" };
        static readonly string[] Middle = { "158,456 282,456 252,540 188,540", "190,582 250,582 278,652 162,652", "148,690 178,684 262,684 292,690 308,736 132,736", "138,762 302,762 278,778 246,786 194,786 162,778" };
        static void Struts(DrawingContext d, Transform fit, Pen only = null)
        {
            var all = new GeometryGroup(); foreach (var s in Side) { var g = Geometry.Parse("M" + s + "Z"); all.Children.Add(g); var m = g.Clone(); m.Transform = new ScaleTransform(-1, 1, 220, 0); all.Children.Add(m); } foreach (var s in Middle) all.Children.Add(Geometry.Parse("M" + s + "Z")); all.Transform = fit; all.Freeze(); if (only != null) { d.DrawGeometry(null, only, all); return; }
            var wall = new SolidColorBrush(Color.FromArgb(110, 255, 255, 255)); d.PushTransform(new TranslateTransform(0, 3)); d.DrawGeometry(wall, new Pen(wall, 9) { LineJoin = PenLineJoin.Round }, all); d.Pop();
            var dark = Down(20, 46); d.DrawGeometry(dark, new Pen(dark, 9) { LineJoin = PenLineJoin.Round }, all);
        }
        static Point Corner(Point c, double r, int k) { double a = Math.PI / 3 * k + Math.PI / 6; return new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)); }
    }
}
