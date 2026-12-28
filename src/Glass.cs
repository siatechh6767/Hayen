using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

namespace Hayen
{
    public static class Res
    {
        public static Stream Open(string n) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(n); }
        public static BitmapImage Image(string n)
        {
            var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = Open(n); b.EndInit(); b.Freeze(); return b;
        }
        public static string Text(string n) { using (var r = new StreamReader(Open(n))) return r.ReadToEnd(); }
    }

    public class LensEffect : ShaderEffect
    {
        static readonly PixelShader shader = Load();
        static PixelShader Load() { var p = new PixelShader(); p.SetStreamSource(Res.Open("LiquidGlass.ps")); p.Freeze(); return p; }
        static DependencyProperty D(string n, int reg, double v) { return DependencyProperty.Register(n, typeof(double), typeof(LensEffect), new UIPropertyMetadata(v, PixelShaderConstantCallback(reg))); }
        public static readonly DependencyProperty InputProperty = RegisterPixelShaderSamplerProperty("Input", typeof(LensEffect), 0);
        public static readonly DependencyProperty SizeProperty = DependencyProperty.Register("Size", typeof(Point), typeof(LensEffect), new UIPropertyMetadata(new Point(1, 1), PixelShaderConstantCallback(0)));
        public static readonly DependencyProperty RadiusProperty = D("Radius", 1, 24), DepthProperty = D("Depth", 2, 22), StrengthProperty = D("Strength", 3, 34),
            TintProperty = D("Tint", 4, .05), GainProperty = D("Gain", 5, .62), RimProperty = D("Rim", 6, .6), GlowProperty = D("Glow", 8, 0), ShadeProperty = D("Shade", 9, 0);
        public static readonly DependencyProperty PointerProperty = DependencyProperty.Register("Pointer", typeof(Point), typeof(LensEffect), new UIPropertyMetadata(new Point(), PixelShaderConstantCallback(7)));
        public static readonly DependencyProperty HueProperty = DependencyProperty.Register("Hue", typeof(Point3D), typeof(LensEffect), new UIPropertyMetadata(new Point3D(1, 1, 1), PixelShaderConstantCallback(10)));
        public LensEffect()
        {
            PixelShader = shader;
            foreach (var p in new[] { InputProperty, SizeProperty, RadiusProperty, DepthProperty, StrengthProperty, TintProperty, GainProperty, RimProperty, PointerProperty, GlowProperty, ShadeProperty, HueProperty }) UpdateShaderValue(p);
        }
    }

    /// <summary>The blurred backdrop, a grey picture painted in the colours of the look. Glass panels sample it at their own position.</summary>
    public static class Backdrop
    {
        public static FrameworkElement Root; public static Rect Area = new Rect(0, 0, 1, 1);
        static readonly Dictionary<string, BitmapSource> cache = new Dictionary<string, BitmapSource>(); static Skin of;
        static BitmapSource Get(int blur, bool glass)
        {
            if (of != Theme.Look) { cache.Clear(); of = Theme.Look; } string n = (Theme.Light ? "light" : "dark") + blur + ".jpg", key = n + (glass && !plain); BitmapSource b;
            if (!cache.TryGetValue(key, out b)) { b = Res.Image(n); cache[key] = b = plain ? b : Paint(b, glass); } return b;
        }
        static bool plain { get { return Theme.Look == Skin.Dark[0] || Theme.Look == Skin.Light[0]; } }
        /// <summary>Brings the grey picture to the brightness of the look, and to its colour unless glass will add that. A little noise keeps dark slopes free of steps.</summary>
        static BitmapSource Paint(BitmapSource s, bool glass)
        {
            var grey = new FormatConvertedBitmap(s, PixelFormats.Gray8, null, 0); int w = s.PixelWidth, h = s.PixelHeight, step = (w + 3) & ~3; var a = new byte[step * h]; grey.CopyPixels(a, step, 0); var o = new byte[w * h * 3]; var c = Theme.Look.Back; var p = (Theme.Light ? Skin.Light : Skin.Dark)[0].Back;
            double kb = (double)c.B / p.B, kg = (double)c.G / p.G, kr = (double)c.R / p.R; if (glass) kb = kg = kr = Theme.Light ? 1 : Theme.Dim; uint r = 2463534242;
            for (int y = 0, i = 0; y < h; y++) for (int x = 0; x < w; x++) { r ^= r << 13; r ^= r >> 17; r ^= r << 5; double v = a[y * step + x], n = (r & 255) / 256.0; o[i++] = (byte)Math.Min(255, v * kb + n); o[i++] = (byte)Math.Min(255, v * kg + n); o[i++] = (byte)Math.Min(255, v * kr + n); }
            var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr24, null, o, w * 3); b.Freeze(); return b;
        }
        public static BitmapSource Sharp { get { return Get(Settings.Now.Blur, false); } } public static BitmapSource Frost { get { return Get(Settings.Now.Blur == 2 ? 3 : Settings.Now.Blur, true); } }
        public static readonly List<Glass> Panels = new List<Glass>();
        static Point aim, at;
        public static TranslateTransform Shift = new TranslateTransform();
        const double Reach = 15;

        public static void Init(FrameworkElement root) { Root = root; Motion.Frame += Step; }
        public static void Resize(double w, double h)
        {
            double k = Math.Max((w + 4 * Reach) / Sharp.PixelWidth, (h + 4 * Reach) / Sharp.PixelHeight);
            double bw = Sharp.PixelWidth * k, bh = Sharp.PixelHeight * k; Area = new Rect((w - bw) / 2, (h - bh) / 2, bw, bh); Touch();
        }
        public static void Look(double nx, double ny) { if (Motion.Reduced) return; aim = new Point(-nx * Reach, -ny * Reach); Motion.Kick(1.3); }
        static bool dirty; public static void Touch() { dirty = true; Motion.Kick(.05); }
        static void Step()
        {
            if (dirty) { dirty = false; foreach (var p in Panels) p.Track(Area); }
            double dx = aim.X - at.X, dy = aim.Y - at.Y; if (Math.Abs(dx) + Math.Abs(dy) < .02) return;
            at = new Point(at.X + dx * .07, at.Y + dy * .07); Shift.X = at.X; Shift.Y = at.Y;
        }
    }

    /// <summary>A panel of liquid glass.</summary>
    public class Glass : Grid
    {
        public readonly LensEffect Lens; readonly Rectangle plate; readonly ImageBrush brush;
        Rect box = Rect.Empty; bool lit;
        public static readonly bool Shaders = !Bench.Off.Contains("shader") && RenderCapability.IsPixelShaderVersionSupported(3, 0) && (RenderCapability.Tier >> 16) > 0;

        public Glass(double radius, double tint = .05, double rim = .55, double depth = 22, bool interactive = false)
        {
            plate = new Rectangle { IsHitTestVisible = true };
            if (Shaders)
            {
                brush = new ImageBrush(Backdrop.Frost) { Stretch = Stretch.Fill, ViewboxUnits = BrushMappingMode.RelativeToBoundingBox };
                plate.Fill = brush; plate.Effect = Lens = new LensEffect();
                bool black = Theme.Look == Skin.Dark[1]; if (black) tint *= .45; else if (Theme.Light && !Theme.Look.Plain) tint += .05; Set(LensEffect.RadiusProperty, radius); var hue = Theme.Hue; Lens.SetValue(LensEffect.HueProperty, new Point3D(hue.R / 255.0, hue.G / 255.0, hue.B / 255.0)); Set(LensEffect.TintProperty, Theme.Light ? .44 + tint * .9 : tint); if (Theme.Light) { Set(LensEffect.GainProperty, .46); Set(LensEffect.ShadeProperty, .20); } Set(LensEffect.RimProperty, Theme.Light ? rim * .2 : rim); Set(LensEffect.DepthProperty, depth); Set(LensEffect.StrengthProperty, depth * 1.6);
            }
            else
            {
                plate.RadiusX = plate.RadiusY = radius; byte t = (byte)(255 * (tint + .03));
                plate.Fill = new SolidColorBrush(Theme.Light ? Color.FromArgb(150, Theme.Look.Panel.R, Theme.Look.Panel.G, Theme.Look.Panel.B) : Color.FromArgb(t, Theme.Look.Ink.R, Theme.Look.Ink.G, Theme.Look.Ink.B)); plate.Stroke = new SolidColorBrush(Theme.Ink(.18));
            }
            Children.Add(new Grid { Children = { plate }, CacheMode = new BitmapCache() }); // the lens reruns only when its light or size changes
            SizeChanged += (s, e) => { if (Lens != null) Lens.SetValue(LensEffect.SizeProperty, new Point(Math.Max(1, ActualWidth), Math.Max(1, ActualHeight))); Backdrop.Touch(); };
            Loaded += (s, e) => { if (!Backdrop.Panels.Contains(this)) Backdrop.Panels.Add(this); Backdrop.Touch(); };
            Unloaded += (s, e) => Backdrop.Panels.Remove(this);
            IsVisibleChanged += (s, e) => { if (IsVisible) Backdrop.Touch(); };
            if (interactive) React(this);
        }
        void Set(DependencyProperty p, double v) { Lens.SetValue(p, v); }
        public void Animate(DependencyProperty p, double v, double sec = .3) { if (Lens != null) Motion.To(Lens, p, v, sec); }

        /// <summary>Light follows the pointer while it is over the given element.</summary>
        public void React(UIElement over)
        {
            if (Lens == null) return;
            over.MouseMove += (s, e) => { Lens.SetValue(LensEffect.PointerProperty, e.GetPosition(this)); if (!lit) { lit = true; Animate(LensEffect.GlowProperty, 1, .35); } };
            over.MouseLeave += (s, e) => { lit = false; Animate(LensEffect.GlowProperty, 0, .6); };
        }
        public void Track(Rect area)
        {
            if (brush == null || !IsVisible || ActualWidth < 1 || Backdrop.Root == null || !Backdrop.Root.IsAncestorOf(this)) return;
            var o = new Point(); for (DependencyObject e = this; e != null && e != Backdrop.Root; e = VisualTreeHelper.GetParent(e)) { var k = VisualTreeHelper.GetOffset((Visual)e); o.Offset(k.X, k.Y); } var r = new Rect(o, new Size(ActualWidth, ActualHeight));
            var v = new Rect((r.X - area.X) / area.Width, (r.Y - area.Y) / area.Height, Math.Max(1e-4, r.Width / area.Width), Math.Max(1e-4, r.Height / area.Height));
            if (!box.IsEmpty && Math.Abs(v.X - box.X) + Math.Abs(v.Y - box.Y) + Math.Abs(v.Width - box.Width) + Math.Abs(v.Height - box.Height) < 1e-5) return;
            box = v; brush.Viewbox = v;
        }
    }
}
