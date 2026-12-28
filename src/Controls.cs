using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Hayen
{
    public static class Ui
    {
        public static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        /// <summary>Clean system faces, with the right one for each script first.</summary>
        public static FontFamily Face()
        {
            string noto = L.Now == "ko" ? "Noto Sans KR" : L.Now == "ja" ? "Noto Sans JP" : L.Now == "zh" ? "Noto Sans SC" : null; bool has = noto != null && Has(noto); strong = has || L.Now == "zh" ? FontWeights.Medium : FontWeights.SemiBold; // Noto and YaHei have no semibold, and their bold is too heavy for labels
            string s = L.Now == "ja" ? "Yu Gothic UI" : L.Now == "zh" ? "Microsoft YaHei UI" : "Malgun Gothic"; return new FontFamily((has ? noto + ", " : "") + "Segoe UI Variable Text, Segoe UI, " + s + ", Malgun Gothic, Yu Gothic UI, Microsoft YaHei UI");
        }
        static FontWeight strong = FontWeights.SemiBold;
        static bool Has(string n) { try { GlyphTypeface g; return new Typeface(n).TryGetGlyphTypeface(out g) && g.Win32FamilyNames.Values.Concat(g.FamilyNames.Values).Any(x => x.StartsWith(n)); } catch { return false; } }
        public static SolidColorBrush W(double a) { return new SolidColorBrush(Theme.Ink(a)); }
        public static Color C(double a) { return Theme.Ink(a); }
        public static SolidColorBrush S(Color c) { return new SolidColorBrush(c); }
        public static TextBlock Text(string s, double size, double alpha = 1, FontWeight? w = null)
        {
            return new TextBlock { Text = L.T(s), FontSize = size, Foreground = W(Theme.Light ? alpha + (1 - alpha) * .45 : alpha), FontWeight = w == FontWeights.SemiBold ? strong : w ?? FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        }
        public static TextBlock Icon(string g, double size, double alpha = 1) { var t = Text(g, size * .92, alpha); t.FontFamily = Icons; t.HorizontalAlignment = HorizontalAlignment.Center; return t; }
        public static T At<T>(this T e, double l = 0, double t = 0, double r = 0, double b = 0) where T : FrameworkElement { e.Margin = new Thickness(l, t, r, b); return e; }
        public static T Cell<T>(this T e, int col, int row = 0, int cs = 1, int rs = 1) where T : UIElement { Grid.SetColumn(e, col); Grid.SetRow(e, row); Grid.SetColumnSpan(e, cs); Grid.SetRowSpan(e, rs); return e; }
        public static Grid Cols(params string[] w) { var g = new Grid(); foreach (var s in w) g.ColumnDefinitions.Add(new ColumnDefinition { Width = Len(s) }); return g; }
        public static Grid Rows(params string[] w) { var g = new Grid(); foreach (var s in w) g.RowDefinitions.Add(new RowDefinition { Height = Len(s) }); return g; }
        static GridLength Len(string s) { return (GridLength)new GridLengthConverter().ConvertFromInvariantString(s); }
        /// <summary>Takes an element out of the panel it was put in, so that it can go elsewhere.</summary>
        public static T Alone<T>(this T e) where T : FrameworkElement { var p = e.Parent as Panel; if (p != null) p.Children.Remove(e); return e; }
        public static T Add<T>(this T p, params UIElement[] kids) where T : Panel { foreach (var k in kids) p.Children.Add(k); return p; }
        public static StackPanel Row(params UIElement[] kids) { return new StackPanel { Orientation = Orientation.Horizontal }.Add(kids); }
        public static StackPanel Col(params UIElement[] kids) { return new StackPanel().Add(kids); }

        /// <summary>Old text slides up and out, new text slides in.</summary>
        public static void Swap(TextBlock t, string s)
        {
            s = L.T(s); if (t.Text == s) return;
            if (!t.IsVisible || Motion.Reduced) { t.Text = s; return; }
            t.Tag = s; var x = Motion.Rig(t);
            Motion.To(x.T, TranslateTransform.YProperty, -7, .14); Motion.To(t, UIElement.OpacityProperty, 0, .13, null, 0, null, () =>
            {
                t.Text = (string)t.Tag; Motion.To(x.T, TranslateTransform.YProperty, 0, .5, Motion.Soft, 0, 9); Motion.To(t, UIElement.OpacityProperty, 1, .28);
            });
        }
    }

    /// <summary>Base for every tappable thing: press spring, focus ring, disabled fade.</summary>
    public class Tap : Button
    {
        readonly Border ring; protected readonly Grid Body = new Grid(); public double PressScale = .955, HoverScale = 1.0;
        public Tap(double radius)
        {
            var f = new FrameworkElementFactory(typeof(ContentPresenter));
            Template = new ControlTemplate(typeof(Button)) { VisualTree = f };
            FocusVisualStyle = null; Cursor = Cursors.Hand; Background = Brushes.Transparent; Foreground = Ui.W(1);
            HorizontalContentAlignment = HorizontalAlignment.Stretch; VerticalContentAlignment = VerticalAlignment.Stretch;
            ring = new Border { CornerRadius = new CornerRadius(radius + 3), BorderBrush = Ui.W(.95), BorderThickness = new Thickness(2), Margin = new Thickness(-4), Opacity = 0, IsHitTestVisible = false };
            Panel.SetZIndex(ring, 9); Body.Children.Add(ring); Body.Background = Brushes.Transparent; Content = Body; Motion.Rig(this);
            IsEnabledChanged += (s, e) => { Cursor = IsEnabled ? Cursors.Hand : Cursors.Arrow; Motion.To(Body, OpacityProperty, IsEnabled ? 1 : .34, .3); };
        }
        protected override void OnIsPressedChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnIsPressedChanged(e);
            if (IsPressed) Motion.Scale(this, PressScale, .16); else Motion.Scale(this, IsMouseOver ? HoverScale : 1, .55, Motion.Bouncy);
        }
        protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); if (HoverScale != 1) Motion.Scale(this, HoverScale, .45, Motion.Soft); }
        protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); Motion.Scale(this, 1, .5, Motion.Soft); }
        protected override void OnIsKeyboardFocusedChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnIsKeyboardFocusedChanged(e);
            Motion.To(ring, OpacityProperty, IsKeyboardFocused && InputManager.Current.MostRecentInputDevice is KeyboardDevice ? .9 : 0, .18);
        }
    }

    public class Pill : Tap
    {
        public readonly TextBlock Label;
        public Pill(string text, Action click, bool primary = false, double height = 42, string icon = null) : base(height / 2)
        {
            Height = height; AutomationProperties.SetName(this, L.T(text));
            Label = Ui.Text(text, 13.5, 1, FontWeights.SemiBold); Label.HorizontalAlignment = HorizontalAlignment.Center;
            var row = Ui.Row(); row.HorizontalAlignment = HorizontalAlignment.Center; row.Margin = new Thickness(20, 0, 20, 1);
            TextBlock ic = null; if (icon != null) { ic = Ui.Icon(icon, 13).At(0, 1, 8); row.Children.Add(ic); }
            row.Children.Add(Label);
            if (primary)
            {
                var fill = Ui.S(Theme.Solid); Body.Children.Add(new Border { CornerRadius = new CornerRadius(height / 2), Background = fill });
                Label.Foreground = Ui.S(Theme.OnSolid); if (ic != null) ic.Foreground = Label.Foreground;
                MouseEnter += (s, e) => Motion.Colour(fill, Theme.SolidHover); MouseLeave += (s, e) => Motion.Colour(fill, Theme.Solid, .4);
            }
            else { var g = new Glass(height / 2, .085, .5, 12); g.React(this); Body.Children.Add(g); }
            Body.Children.Add(row); if (click != null) Click += (s, e) => click();
        }
    }

    public class Round : Tap
    {
        public Round(string icon, string name, Action click, double size = 38, double iconSize = 12) : base(size / 2)
        {
            Width = Height = size; PressScale = .88; HoverScale = 1.06; AutomationProperties.SetName(this, L.T(name)); ToolTip = null;
            var g = new Glass(size / 2, .085, .5, 11); g.React(this); Body.Children.Add(g); Body.Children.Add(Ui.Icon(icon, iconSize, .92)); Click += (s, e) => click();
        }
    }

    /// <summary>Segmented control with a thumb that springs between options.</summary>
    public class Segments : Grid
    {
        readonly Border thumb; public readonly List<Tap> taps = new List<Tap>(); readonly List<SolidColorBrush> inks = new List<SolidColorBrush>(); int index = -1; readonly Xf x;
        public Segments(string name, string[] items, Action<int> pick)
        {
            Height = 42; Children.Add(new Border { CornerRadius = new CornerRadius(21), Background = Ui.W(.06), BorderBrush = Ui.W(.07), BorderThickness = new Thickness(1) });
            thumb = new Border { CornerRadius = new CornerRadius(17), Background = Ui.S(Theme.Solid), Margin = new Thickness(4), HorizontalAlignment = HorizontalAlignment.Left, Opacity = 0 };
            x = Motion.Rig(thumb); Children.Add(thumb);
            var g = new Grid { Margin = new Thickness(4) }; Children.Add(g);
            for (int i = 0; i < items.Length; i++)
            {
                int k = i; g.ColumnDefinitions.Add(new ColumnDefinition()); var ink = Ui.W(.78); inks.Add(ink);
                var t = new Seg(items[i], ink); t.Click += (s, e) => pick(k); AutomationProperties.SetName(t, L.T(name) + " " + L.T(items[i])); taps.Add(t); g.Children.Add(t.Cell(i));
            }
            SizeChanged += (s, e) => Place(false);
        }
        class Seg : Tap { public Seg(string s, Brush ink) : base(17) { PressScale = .92; var t = Ui.Text(s, 13, 1, FontWeights.SemiBold); t.Foreground = ink; t.HorizontalAlignment = HorizontalAlignment.Center; Body.Children.Add(t.At(0, 0, 0, 1)); } }
        public void Select(int i) { if (i == index) return; bool first = index < 0; index = i; Place(!first); }
        void Place(bool move)
        {
            for (int i = 0; i < inks.Count; i++) Motion.Colour(inks[i], i == index ? Theme.OnSolid : Ui.C(.78));
            if (ActualWidth < 10) return; double w = (ActualWidth - 8) / taps.Count; thumb.Width = w;
            Motion.To(thumb, OpacityProperty, index < 0 ? 0 : 1, .25); if (index < 0) return;
            if (move)
            {
                Motion.To(x.T, TranslateTransform.XProperty, index * w, .55, Motion.Soft);
                Motion.To(x.S, ScaleTransform.ScaleYProperty, .9, .12, null, 0, null, () => Motion.To(x.S, ScaleTransform.ScaleYProperty, 1, .5, Motion.Bouncy));
            }
            else { x.T.BeginAnimation(TranslateTransform.XProperty, null); x.T.X = index * w; }
        }
    }

    public class Toggle : Tap
    {
        readonly SolidColorBrush track = Ui.W(.13), knobFill = new SolidColorBrush(Colors.White); readonly Border knob; bool on;
        public Toggle(string name, Action flip) : base(16)
        {
            Width = 56; Height = 32; PressScale = 1; AutomationProperties.SetName(this, L.T(name));
            Body.Children.Add(new Border { CornerRadius = new CornerRadius(16), Background = track, BorderBrush = Ui.W(.12), BorderThickness = new Thickness(1) });
            knob = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = knobFill, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(4) }; Motion.Rig(knob); Body.Children.Add(knob);
            Click += (s, e) => flip();
        }
        protected override void OnIsPressedChanged(DependencyPropertyChangedEventArgs e) { base.OnIsPressedChanged(e); Motion.To(knob, WidthProperty, IsPressed ? 30 : 24, .4, Motion.Soft, 0, knob.ActualWidth > 0 ? knob.ActualWidth : 24); }
        public void Set(bool v)
        {
            AutomationProperties.SetItemStatus(this, L.T(v ? "켜짐" : "꺼짐")); if (v == on) return; on = v;
            Motion.To(Motion.Rig(knob).T, TranslateTransform.XProperty, on ? 24 : 0, .55, Motion.Bouncy);
            Motion.Colour(track, on ? Theme.Look.Plain ? Ui.C(.95) : Theme.Solid : Ui.C(.13), .28); Motion.Colour(knobFill, on ? Theme.OnSolid : Colors.White, .28);
        }
    }

    /// <summary>A small drawing of the app in one look, with its name.</summary>
    public class Sample : Tap
    {
        readonly Border frame;
        public Sample(Skin k, Action pick) : base(14)
        {
            AutomationProperties.SetName(this, L.T(k.Name)); PressScale = .95; HoverScale = 1.025;
            var side = new Border { Width = 34, CornerRadius = new CornerRadius(7), Background = Ui.S(k.Panel), BorderBrush = Ui.S(k.Line), BorderThickness = new Thickness(1), Child = new Border { Height = 9, CornerRadius = new CornerRadius(4.5), Background = Ui.S(k.Solid), Margin = new Thickness(5, 8, 5, 0), VerticalAlignment = VerticalAlignment.Top } };
            var lines = Ui.Col(new Border { Height = 5, Width = 42, CornerRadius = new CornerRadius(2.5), Background = Ui.S(k.Ink), HorizontalAlignment = HorizontalAlignment.Left }, new Border { Height = 9, CornerRadius = new CornerRadius(4.5), Background = Ui.S(k.Solid), Margin = new Thickness(0, 14, 14, 0) }).At(9, 11, 9, 0);
            var card = new Border { CornerRadius = new CornerRadius(7), Background = Ui.S(k.Panel), BorderBrush = Ui.S(k.Line), BorderThickness = new Thickness(1), Child = lines, Margin = new Thickness(7, 0, 0, 0) };
            var pic = new Border { Height = 72, CornerRadius = new CornerRadius(11), Background = Ui.S(k.Back), BorderBrush = Ui.S(k.Line), BorderThickness = new Thickness(1), Padding = new Thickness(7), Margin = new Thickness(4), Child = Ui.Cols("Auto", "*").Add(side, card.Cell(1)) };
            frame = new Border { CornerRadius = new CornerRadius(15), BorderBrush = Ui.W(.95), BorderThickness = new Thickness(2), Opacity = 0 }; var name = Ui.Text(k.Name, 12.5, 1, FontWeights.SemiBold).At(4, 3, 4, 0); name.HorizontalAlignment = HorizontalAlignment.Center;
            Body.Children.Add(Ui.Col(new Grid().Add(pic, frame), name)); Click += (s, e) => pick();
        }
        public void Select(bool on) { AutomationProperties.SetItemStatus(this, on ? L.T("켜짐") : ""); Motion.To(frame, OpacityProperty, on ? 1 : 0, .25); }
    }

    /// <summary>A small battery with its level beside it. Takes no room while there is nothing to show.</summary>
    public class Gauge : StackPanel
    {
        const double Full = 19; readonly Border fill; readonly TextBlock text, bolt; Power seen; readonly bool words; readonly SolidColorBrush cell = new SolidColorBrush(Theme.Ink(.92)), ink = new SolidColorBrush(Theme.Ink(.85));
        /// <summary>words: also says "charging" next to the number, where there is room.</summary>
        public Gauge(double size = 13, bool words = false)
        {
            this.words = words;
            Orientation = Orientation.Horizontal; Visibility = Visibility.Collapsed; VerticalAlignment = VerticalAlignment.Center;
            fill = new Border { Height = 7, CornerRadius = new CornerRadius(2), Background = cell, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(1.5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            bolt = Ui.Icon("\uE945", 11, .95); bolt.Foreground = cell; bolt.VerticalAlignment = VerticalAlignment.Center; bolt.Margin = new Thickness(0, 0, 3, 0);
            Children.Add(bolt); Children.Add(new Border { Width = 24, Height = 12, CornerRadius = new CornerRadius(4), BorderBrush = Ui.W(.55), BorderThickness = new Thickness(1), Child = fill, VerticalAlignment = VerticalAlignment.Center }); Children.Add(new Border { Width = 2, Height = 5, CornerRadius = new CornerRadius(0, 1, 1, 0), Background = Ui.W(.55), Margin = new Thickness(1, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center });
            text = Ui.Text("", size, .85, FontWeights.SemiBold); text.Foreground = ink; text.VerticalAlignment = VerticalAlignment.Center; Children.Add(text);
        }
        public void Set(Power p)
        {
            if (p == null) { seen = null; Visibility = Visibility.Collapsed; return; } if (p.Same(seen)) return; bool first = seen == null; seen = p; bool on = p.Charging == true;
            Visibility = Visibility.Visible; bolt.Visibility = on ? Visibility.Visible : Visibility.Collapsed; text.Text = on && words ? L.F("{0}% · 충전 중", p.Percent) : p.Percent + "%"; Motion.Colour(cell, on ? Theme.Charge : Theme.Ink(.92), .5); Motion.Colour(ink, on ? Theme.Charge : Theme.Ink(.85), .5); string s = on ? L.F("배터리 {0}% · 충전 중", p.Percent) : L.F("배터리 {0}%", p.Percent); AutomationProperties.SetName(text, s); ToolTip = s;
            double w = Math.Max(2.5, Full * p.Percent / 100); Motion.To(fill, WidthProperty, w, .7, Motion.Soft, 0, first ? 0 : fill.ActualWidth);
        }
    }

    /// <summary>Logarithmic DPI slider, 50-30000 in steps of 50.</summary>
    public class DpiSlider : Grid
    {
        public int Max = 30000, Min = 50; protected readonly Border Track, fill; readonly Border knob; int value = 800; bool drag; public Action<int> Changed; const double K = 26;
        static readonly DependencyProperty PosProperty = DependencyProperty.Register("Pos", typeof(double), typeof(DpiSlider), new PropertyMetadata(0.0, (o, e) => ((DpiSlider)o).Draw()));
        public DpiSlider()
        {
            Height = 34; Background = Brushes.Transparent; Cursor = Cursors.Hand; Focusable = true; FocusVisualStyle = null; AutomationProperties.SetName(this, "DPI");
            Children.Add(Track = new Border { Height = 8, CornerRadius = new CornerRadius(4), Background = Ui.W(.13) });
            fill = new Border { Height = 8, CornerRadius = new CornerRadius(4), Background = Ui.S(Theme.Fill), HorizontalAlignment = HorizontalAlignment.Left }; Children.Add(fill);
            knob = new Border { Width = K, Height = K, CornerRadius = new CornerRadius(K / 2), Background = Ui.S(Theme.Light ? Theme.Solid : Theme.Look.Ink), HorizontalAlignment = HorizontalAlignment.Left }; if (!Theme.Light && !Theme.Look.Plain) { knob.BorderBrush = Ui.S(Theme.Solid); knob.BorderThickness = new Thickness(5); } Motion.Rig(knob); Children.Add(knob);
            SizeChanged += (s, e) => Draw(); IsEnabledChanged += (s, e) => Motion.To(this, OpacityProperty, IsEnabled ? 1 : .34, .3);
            MouseEnter += (s, e) => Motion.Scale(knob, 1.1, .4, Motion.Bouncy); MouseLeave += (s, e) => { if (!drag) Motion.Scale(knob, 1, .4, Motion.Soft); };
        }
        void Draw() { double p = Math.Max(0, Math.Min(1, (double)GetValue(PosProperty))), w = Math.Max(0, ActualWidth - K); fill.Width = p * w + K / 2; knob.Margin = new Thickness(p * w, 0, 0, 0); }
        protected virtual int Nudge { get { return 50; } }
        protected virtual double Pos(int v) { return Max <= Min ? 0 : Math.Log(Math.Max(1.0, v / (double)Min)) / Math.Log(Max / (double)Min); }
        protected virtual int Val(double p)
        {
            double v = Min * Math.Pow(Max / (double)Min, Math.Max(0, Math.Min(1, p))); int step = v < 3200 ? 50 : v < 10000 ? 100 : 500;
            return Math.Max(Min, Math.Min(Max, (int)Math.Round(v / step) * step));
        }
        public void Set(int v) { value = v; if (!drag) Motion.To(this, PosProperty, Pos(v), .6, Motion.Smooth); }
        void Follow(MouseEventArgs e) { double p = (e.GetPosition(this).X - K / 2) / Math.Max(1, ActualWidth - K); BeginAnimation(PosProperty, null); SetValue(PosProperty, Math.Max(0, Math.Min(1, p))); int v = Val(p); if (v != value) { value = v; if (Changed != null) Changed(v); } }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { drag = true; CaptureMouse(); Focus(); Motion.Scale(knob, 1.22, .4, Motion.Bouncy); Follow(e); e.Handled = true; }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag) Follow(e); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { ReleaseMouseCapture(); }
        protected override void OnLostMouseCapture(MouseEventArgs e) { if (!drag) return; drag = false; Motion.Scale(knob, 1, .5, Motion.Bouncy); Set(value); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            int d = e.Key == Key.Right || e.Key == Key.Up ? Nudge : e.Key == Key.Left || e.Key == Key.Down ? -Nudge : 0; if (d == 0) return;
            e.Handled = true; int v = Math.Max(Min, Math.Min(Max, value + d)); if (v != value && Changed != null) Changed(v);
        }
    }

    /// <summary>Evenly spaced slider with its name and value above it.</summary>
    public class Bar : DpiSlider
    {
        public int Step = 1; readonly TextBlock text = Ui.Text("", 13, 1, FontWeights.SemiBold); readonly string name; public readonly Grid Box; public readonly TextBlock Name2; public Func<int, string> Show = v => v.ToString();
        public Bar(string name, int min, int max, int step, Action<int> changed)
        {
            this.name = L.T(name); Min = min; Max = Math.Max(min + 1, max); Step = Math.Max(1, step); Changed = v => changed(v); Height = 28; AutomationProperties.SetName(this, this.name); System.Windows.Documents.Typography.SetNumeralAlignment(text, FontNumeralAlignment.Tabular);
            var head = Ui.Cols("*", "Auto"); head.Add(Name2 = Ui.Text(name, 13, .75, FontWeights.SemiBold), text.Cell(1)); Box = Ui.Rows("Auto", "Auto"); Box.Add(head, this.Cell(0, 1)); IsEnabledChanged += (s, e) => text.Opacity = IsEnabled ? 1 : .4;
        }
        public void Paint(Brush b) { Track.Background = b; fill.Visibility = Visibility.Hidden; }
        protected override int Nudge { get { return Step; } }
        protected override double Pos(int v) { return (v - Min) / (double)(Max - Min); }
        protected override int Val(double p) { return Math.Max(Min, Math.Min(Max, (int)Math.Round((Min + Math.Max(0, Math.Min(1, p)) * (Max - Min)) / Step) * Step)); }
        public void Put(int v) { Set(v); text.Text = Show(v); AutomationProperties.SetItemStatus(this, text.Text); }
    }

    /// <summary>Number that counts to its new value.</summary>
    public class Counter : TextBlock
    {
        static readonly DependencyProperty NProperty = DependencyProperty.Register("N", typeof(double), typeof(Counter), new PropertyMetadata(0.0, (o, e) => ((Counter)o).Show((double)e.NewValue)));
        int target = -1;
        // rolls in steps of 50, then settles on the exact value (some sensors use steps of 10)
        void Show(double v) { Text = (Math.Abs(v - target) < 25 ? target : (int)Math.Round(v / 50) * 50).ToString("N0"); }
        public void Set(int v, bool now) { if (v == target) return; target = v; if (now) { BeginAnimation(NProperty, null); SetValue(NProperty, (double)v); } else Motion.To(this, NProperty, v, .5); }
    }
}
