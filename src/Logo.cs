using System;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Hayen
{
    /// <summary>The mark, an H with a slanted bar, as vectors so its strokes can draw themselves.</summary>
    public class Logo : Viewbox
    {
        readonly ScaleTransform left = new ScaleTransform(1, 1, 0, 62), right = new ScaleTransform(1, 1, 0, 0), wipe = new ScaleTransform(1, 1, 10, 0);
        static Polygon Stroke(Brush ink, params double[] p) { var g = new Polygon { Fill = ink }; for (int i = 0; i < p.Length; i += 2) g.Points.Add(new Point(p[i], p[i + 1])); return g; }
        public Logo(double size)
        {
            Width = Height = size; var c = new Canvas { Width = 66, Height = 62 }; Child = c; var ink = Ui.W(1);
            var a = Stroke(ink, 0, 0, 10.5, 0, 10.5, 62, 0, 62); a.RenderTransform = left; var b = Stroke(ink, 55.5, 0, 66, 0, 66, 62, 55.5, 62); b.RenderTransform = right;
            var bar = Stroke(ink, 10, 21, 56, 32, 56, 42.5, 10, 31.5); bar.Clip = new RectangleGeometry(new Rect(10, 0, 46, 62)) { Transform = wipe }; c.Add(a, b, bar);
        }
        /// <summary>One post grows up, the other down, then the bar joins them.</summary>
        public void Open(double delay)
        {
            Motion.To(left, ScaleTransform.ScaleYProperty, 1, .8, null, delay, 0); Motion.To(right, ScaleTransform.ScaleYProperty, 1, .8, null, delay + .1, 0); Motion.To(wipe, ScaleTransform.ScaleXProperty, 1, .65, null, delay + .42, 0);
        }
        /// <summary>The drawing backwards: the bar draws back, then the posts go the way they came.</summary>
        public void Close(double delay)
        {
            Motion.To(wipe, ScaleTransform.ScaleXProperty, 0, .3, Motion.Glide, delay); Motion.To(left, ScaleTransform.ScaleYProperty, 0, .34, Motion.Glide, delay + .18); Motion.To(right, ScaleTransform.ScaleYProperty, 0, .34, Motion.Glide, delay + .22);
        }
        public void Nudge() { Motion.To(wipe, ScaleTransform.ScaleXProperty, 1, .6, null, 0, 0); }

        class Letter : TextBlock { protected override AutomationPeer OnCreateAutomationPeer() { return null; } } // the window title already says it
        /// <summary>HAYEN in widely spaced capitals.</summary>
        public static StackPanel Word(double size, double gap, FontWeight weight)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            foreach (char ch in "HAYEN") row.Children.Add(new Letter { Text = ch.ToString(), FontSize = size, FontWeight = weight, Foreground = Ui.W(1), Margin = new Thickness(row.Children.Count == 0 ? 0 : gap, 0, 0, 0) });
            return row;
        }
    }

    /// <summary>The opening: straight on the desktop, the mark draws itself and the name rises under it. Once everything is loaded the window grows out of them while the mark flies to its place in the sidebar.</summary>
    public class Splash : Grid
    {
        public const double W = 280, H = 210, Shrink = .62; // the small shape the window grows from, and how long it takes to become that again
        public const double Least = 1.75; // seconds the drawing needs before it may leave
        readonly Logo mark = new Logo(96); readonly StackPanel word = Logo.Word(32, 12, FontWeights.SemiBold); readonly StackPanel all; readonly System.Windows.Media.Effects.DropShadowEffect near, far;
        public Splash()
        {
            // there is no backdrop, so a tight and a wide halo of the opposite tone keep mark and name readable on any wallpaper
            Panel.SetZIndex(this, 9); IsHitTestVisible = false; var against = Theme.Light ? Colors.White : Colors.Black; near = Halo(against, 3, .75); far = Halo(against, 16, .5);
            all = Ui.Col(mark, word.At(0, 24)); all.Margin = new Thickness(24); all.Effect = near; var outer = new Grid { Effect = far, Children = { all }, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; Children.Add(outer);
        }
        static System.Windows.Media.Effects.DropShadowEffect Halo(Color c, double blur, double strength) { return new System.Windows.Media.Effects.DropShadowEffect { Color = c, BlurRadius = blur, ShadowDepth = 0, Opacity = strength }; }
        void Halos(double sec) { foreach (var h in new[] { near, far }) Motion.To(h, System.Windows.Media.Effects.DropShadowEffect.OpacityProperty, 0, sec); }
        public void Play()
        {
            mark.Open(.1); double d = .6; foreach (UIElement e in word.Children) { Motion.To(e, OpacityProperty, 1, .6, null, d, 0); Motion.To(Motion.Rig(e).T, TranslateTransform.YProperty, 0, .8, null, d, 16); d += .075; }
            // a slow device: breathe until it has answered
            all.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(1, .5, TimeSpan.FromSeconds(.9)) { BeginTime = TimeSpan.FromSeconds(Least + .5), AutoReverse = true, RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever, EasingFunction = new System.Windows.Media.Animation.SineEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut } });
        }
        /// <summary>The way out, in seconds from the start until nothing is left to see.</summary>
        public const double Out = 1.6;
        /// <summary>The opening in reverse: the window shrinks into the mark while it flies back to the middle, the name comes and leaves from its last letter to the first, and the mark undraws itself.</summary>
        public void Farewell(FrameworkElement host, Logo from)
        {
            host.UpdateLayout(); if (mark.ActualWidth == 0) return; Fly(host, from, true, Shrink, Motion.Glide); from.Opacity = 0;
            double d = .4; foreach (UIElement e in word.Children) { Motion.To(e, OpacityProperty, 1, .22, null, d, 0); d += .02; }
            d = .84; for (int i = word.Children.Count - 1; i >= 0; i--) { var c = word.Children[i]; MainWindow.After(d, () => { Motion.To(c, OpacityProperty, 0, .24, Motion.Glide); Motion.To(Motion.Rig(c).T, TranslateTransform.YProperty, 14, .28, Motion.Glide); }); d += .05; }
            mark.Close(.98);
        }
        void Fly(FrameworkElement host, Logo at, bool back, double sec, System.Windows.Media.Animation.IEasingFunction ease, Action done = null)
        {
            var a = mark.TransformToAncestor(host).Transform(new Point()); var b = at.TransformToAncestor(host).Transform(new Point()); var x = Motion.Rig(mark, 0, 0); double k = at.ActualWidth / mark.ActualWidth, dx = b.X - a.X, dy = b.Y - a.Y; double? none = null;
            Motion.To(x.T, TranslateTransform.XProperty, back ? 0 : dx, sec, ease, 0, back ? dx : none); Motion.To(x.T, TranslateTransform.YProperty, back ? 0 : dy, sec, ease, 0, back ? dy : none);
            Motion.To(x.S, ScaleTransform.ScaleXProperty, back ? 1 : k, sec, ease, 0, back ? k : none); Motion.To(x.S, ScaleTransform.ScaleYProperty, back ? 1 : k, sec, ease, 0, back ? k : none, done);
        }
        /// <summary>Hands over: reveal starts the app's own entrance, done runs when the mark has landed.</summary>
        public void Leave(FrameworkElement host, Func<Logo> target, Action reveal, Action done)
        {
            Motion.To(all, OpacityProperty, 1, .2); var to = target(); to.Opacity = 0; Motion.To(((Panel)to.Parent).Children[1], OpacityProperty, 1, .4, null, .5, 0); reveal();
            Motion.To(word, OpacityProperty, 0, .24); Halos(.35); Fly(host, to, false, .85, null, () => { to.Opacity = 1; done(); });
        }
    }
}
