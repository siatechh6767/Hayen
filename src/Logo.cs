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

    /// <summary>The opening: the mark draws itself, then flies to its place in the sidebar while the app appears behind it.</summary>
    public class Splash : Grid
    {
        public const double W = 380, H = 316, Shrink = .62; // the tile it is drawn on, and how long the window takes to become it
        public const double Least = 1.9; // seconds the drawing needs before it may leave
        readonly Border cover, fill; readonly Logo mark = new Logo(64); readonly StackPanel word, below; readonly TextBlock note;
        public Splash()
        {
            Panel.SetZIndex(this, 9); cover = new Border { Background = Ui.S(Theme.Base) }; word = Logo.Word(34, 11, FontWeights.Normal).At(0, 22);
            fill = new Border { Background = Ui.W(1), CornerRadius = new CornerRadius(1.5), RenderTransform = new ScaleTransform(0, 1) };
            var line = new Border { Width = 196, Height = 3, CornerRadius = new CornerRadius(1.5), Background = Ui.W(.2), Child = fill }; note = Ui.Text("작업 공간을 준비하고 있습니다…", 13.5, .8).At(0, 16); note.HorizontalAlignment = HorizontalAlignment.Center;
            below = Ui.Col(line, note).At(0, 40); below.HorizontalAlignment = HorizontalAlignment.Center;
            var all = Ui.Col(mark, word, below); all.VerticalAlignment = VerticalAlignment.Center; all.HorizontalAlignment = HorizontalAlignment.Center; this.Add(cover, all);
        }
        public void Play()
        {
            mark.Open(.4); double d = .85;
            foreach (UIElement e in word.Children) { Motion.To(e, OpacityProperty, 1, .5, null, d, 0); Motion.To(Motion.Rig(e).T, TranslateTransform.YProperty, 0, .7, null, d, 14); d += .06; }
            Motion.To(below, OpacityProperty, 1, .4, null, 1.05, 0); Motion.To(fill.RenderTransform, ScaleTransform.ScaleXProperty, .7, 1.1, null, 1.1, 0);
        }
        /// <summary>The way out, in seconds from the start until nothing is left to see.</summary>
        public const double Out = 1.55;
        /// <summary>The opening in reverse: the window shrinks to the tile while the mark flies back to it, the line empties, the letters leave from the last to the first, and the mark undraws itself.</summary>
        public void Farewell(FrameworkElement stage, Logo from)
        {
            word.Opacity = below.Opacity = note.Opacity = 0; ((ScaleTransform)fill.RenderTransform).ScaleX = 1; cover.Opacity = 0; IsHitTestVisible = false; stage.UpdateLayout(); if (mark.ActualWidth == 0) return;
            var a = mark.TransformToAncestor(stage).Transform(new Point()); var b = from.TransformToAncestor(stage).Transform(new Point()); var x = Motion.Rig(mark, 0, 0); double k = from.ActualWidth / mark.ActualWidth; from.Opacity = 0;
            Motion.To(cover, OpacityProperty, 1, .36, Motion.Glide); Motion.To(x.T, TranslateTransform.XProperty, 0, Shrink, Motion.Glide, 0, b.X - a.X); Motion.To(x.T, TranslateTransform.YProperty, 0, Shrink, Motion.Glide, 0, b.Y - a.Y);
            Motion.To(x.S, ScaleTransform.ScaleXProperty, 1, Shrink, Motion.Glide, 0, k); Motion.To(x.S, ScaleTransform.ScaleYProperty, 1, Shrink, Motion.Glide, 0, k);
            Motion.To(word, OpacityProperty, 1, .25, null, .42, 0); Motion.To(fill.RenderTransform, ScaleTransform.ScaleXProperty, 0, .42, Motion.Glide, .5); Motion.To(below, OpacityProperty, 1, .2, null, .42, 0); Motion.To((UIElement)fill.Parent, OpacityProperty, 0, .2, null, .86);
            double d = .78; for (int i = word.Children.Count - 1; i >= 0; i--) { var c = word.Children[i]; Motion.To(c, OpacityProperty, 0, .2, Motion.Glide, d); Motion.To(Motion.Rig(c).T, TranslateTransform.YProperty, 14, .24, Motion.Glide, d); d += .04; }
            mark.Close(.86);
        }
        /// <summary>Fills the line, then hands over: reveal starts the app's own entrance, done runs when the mark has landed.</summary>
        public void Leave(FrameworkElement stage, Func<Logo> target, Action reveal, Action done)
        {
            Motion.To(fill.RenderTransform, ScaleTransform.ScaleXProperty, 1, .3, null, 0, null, () =>
            {
                var to = target(); to.Opacity = 0; Motion.To(((Panel)to.Parent).Children[1], OpacityProperty, 1, .4, null, .6, 0); reveal(); IsHitTestVisible = false;
                var a = mark.TransformToAncestor(stage).Transform(new Point()); var b = to.TransformToAncestor(stage).Transform(new Point()); var x = Motion.Rig(mark, 0, 0); double k = to.ActualWidth / mark.ActualWidth;
                Motion.To(word, OpacityProperty, 0, .22); Motion.To(below, OpacityProperty, 0, .18); Motion.To(cover, OpacityProperty, 0, .6, null, .08);
                Motion.To(x.T, TranslateTransform.XProperty, b.X - a.X, .85); Motion.To(x.T, TranslateTransform.YProperty, b.Y - a.Y, .85); Motion.To(x.S, ScaleTransform.ScaleXProperty, k, .85);
                Motion.To(x.S, ScaleTransform.ScaleYProperty, k, .85, null, 0, null, () => { to.Opacity = 1; done(); });
            });
        }
    }
}
