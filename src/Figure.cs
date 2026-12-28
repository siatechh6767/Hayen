using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Hayen
{
    /// <summary>
    /// The picture of a device on its card. A new device is drawn as a line, filled with colour and lit last; one that is unplugged runs the same way back.
    /// Everything follows one number from 0 (nothing there) to 1 (finished), so a card that is rebuilt halfway goes on where the old one was.
    /// </summary>
    public class Figure : Grid
    {
        public const double Sec = 2, Back = 1.2; const double Drawn = .42, Filled = .84, Faint = .38; // where the line is complete, where the colour is
        public readonly Image Full; readonly Item item; Image grey, lines; Viewbox frame; Path edge; double length;
        public Figure(Item it, double w, double h)
        {
            item = it; Full = Picture(Portrait.Style.Full); MaxWidth = w; MaxHeight = h; Children.Add(Full);
        }
        Image Picture(Portrait.Style s) { var i = new Image { Source = Portrait.Of(item, s), Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); return i; }
        void Layers()
        {
            if (edge != null) return; Size size; var g = Portrait.Contour(item, out size); double thick = item.Keyboard ? 5 : 7;
            foreach (var f in PathGeometry.CreateFromGeometry(g).Figures) { var at = f.StartPoint; foreach (var s in f.Segments) { var p = s as PolyLineSegment; if (p != null) foreach (var q in p.Points) { length += (q - at).Length; at = q; } var l = s as LineSegment; if (l != null) { length += (l.Point - at).Length; at = l.Point; } } if (f.IsClosed) length += (f.StartPoint - at).Length; }
            length /= thick; edge = new Path { Data = g, Stroke = new SolidColorBrush(Theme.Light ? Color.FromArgb(190, 40, 40, 44) : Color.FromArgb(215, 255, 255, 255)), StrokeThickness = thick, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeDashCap = PenLineCap.Round };
            var c = new Canvas { Width = size.Width, Height = size.Height }; c.Children.Add(edge); frame = new Viewbox { Child = c, Stretch = Stretch.Uniform }; lines = Picture(Portrait.Style.Line); grey = Picture(Portrait.Style.Muted); Children.Insert(0, frame); Children.Insert(1, lines); Children.Insert(2, grey);
        }
        public static readonly DependencyProperty StageProperty = DependencyProperty.Register("Stage", typeof(double), typeof(Figure), new PropertyMetadata(1.0, (o, e) => ((Figure)o).Draw((double)e.NewValue)));
        public double Stage { get { return (double)GetValue(StageProperty); } }
        static double Part(double v, double a, double b) { v = Math.Max(0, Math.Min(1, (v - a) / (b - a))); return v * v * (3 - 2 * v); }
        void Draw(double v)
        {
            if (v >= 1) { Full.Opacity = 1; if (edge != null) frame.Visibility = lines.Visibility = grey.Visibility = Visibility.Collapsed; return; }
            Layers(); frame.Visibility = lines.Visibility = grey.Visibility = Visibility.Visible; double line = Part(v, 0, Drawn), fill = Part(v, Drawn, Filled);
            edge.Visibility = line > .001 ? Visibility.Visible : Visibility.Collapsed; edge.StrokeDashArray = line >= 1 ? null : new DoubleCollection { Math.Max(.01, length * line), length * 2 };
            lines.Opacity = Part(v, Drawn * .45, Drawn); grey.Opacity = fill; Full.Opacity = Part(v, Filled, 1); frame.Opacity = 1 - fill * .999;
        }
        /// <summary>Moves on from a stage to another one, evenly.</summary>
        public void Run(double from, double to, Action done = null) { Motion.To(this, StageProperty, to, Math.Max(.01, Math.Abs(to - from) * (to < from ? Back : Sec)), new System.Windows.Media.Animation.PowerEase { Power = 1 }, 0, from, done); }
        public const double Outline = Drawn;
        /// <summary>A wireless mouse that is asleep, off or out of reach keeps its picture, only fainter.</summary>
        public void Dim(bool faint, bool from) { if (from == faint) { Opacity = faint ? Faint : 1; return; } Motion.To(this, OpacityProperty, faint ? Faint : 1, faint ? .9 : .45, null, 0, from ? Faint : 1); }
    }
}
