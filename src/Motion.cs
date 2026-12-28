using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Hayen
{
    /// <summary>Damped-spring easing: the shape behind every movement in the app.</summary>
    public class Spring : EasingFunctionBase
    {
        public double Damping, Speed; // Speed = natural frequency x duration
        public Spring() : this(.8, 11) { }
        public Spring(double damping, double speed) { Damping = damping; Speed = speed; EasingMode = EasingMode.EaseIn; }
        protected override double EaseInCore(double t)
        {
            double a = Damping * Speed, w = Speed * Math.Sqrt(Math.Max(1e-6, 1 - Damping * Damping));
            Func<double, double> f = x => 1 - Math.Exp(-a * x) * (Math.Cos(w * x) + a / w * Math.Sin(w * x));
            return f(t) + (1 - f(1)) * t;
        }
        protected override Freezable CreateInstanceCore() { return new Spring(Damping, Speed); }
        protected override void CloneCore(Freezable s) { base.CloneCore(s); Take(s); }
        protected override void CloneCurrentValueCore(Freezable s) { base.CloneCurrentValueCore(s); Take(s); }
        protected override void GetAsFrozenCore(Freezable s) { base.GetAsFrozenCore(s); Take(s); }
        protected override void GetCurrentValueAsFrozenCore(Freezable s) { base.GetCurrentValueAsFrozenCore(s); Take(s); }
        void Take(Freezable s) { Damping = ((Spring)s).Damping; Speed = ((Spring)s).Speed; }
    }

    public static class Motion
    {
        public static readonly IEasingFunction Smooth = new Spring(1 - 1e-3, 9);   // no overshoot
        public static readonly IEasingFunction Soft = new Spring(.82, 10);         // a hint of life
        public static readonly IEasingFunction Bouncy = new Spring(.62, 13);       // toggles, taps
        public static readonly IEasingFunction Glide = new CubicEase { EasingMode = EasingMode.EaseInOut }; // for things that leave
        /// <summary>Set while the interface is rebuilt, so the new one starts settled.</summary>
        public static bool Instant;
        public static bool Reduced { get { return Instant || Settings.Now.Calm || !SystemParameters.ClientAreaAnimation; } }

        static double until; static bool hooked; static TimeSpan last = TimeSpan.MinValue;
        public static event Action Frame;
        static double Now { get { return Environment.TickCount / 1000.0; } }

        /// <summary>Runs Frame each vsync for a while, then unhooks so an idle window costs nothing.</summary>
        public static void Kick(double seconds)
        {
            until = Math.Max(until, Now + seconds);
            if (!hooked) { hooked = true; CompositionTarget.Rendering += Tick; }
        }
        static void Tick(object s, EventArgs e)
        {
            bool done = Now > until; var t = ((RenderingEventArgs)e).RenderingTime; if (t == last && !done) return; last = t; // a hidden window has no new frames, and must still come to an end
            if (Frame != null) Frame();
            if (done) { CompositionTarget.Rendering -= Tick; hooked = false; until = 0; }
        }

        public static void To(IAnimatable o, DependencyProperty p, double to, double sec, IEasingFunction ease = null, double delay = 0, double? from = null, Action done = null)
        {
            if (Reduced) { sec = .01; delay = 0; }
            var a = new DoubleAnimation { To = to, Duration = TimeSpan.FromSeconds(sec), EasingFunction = ease ?? Smooth };
            if (from.HasValue)
            {
                a.From = from;
                if (delay > 0) { o.BeginAnimation(p, null); ((DependencyObject)o).SetValue(p, from.Value); }
            }
            if (delay > 0) a.BeginTime = TimeSpan.FromSeconds(delay);
            if (done != null) a.Completed += (s, e) => done();
            o.BeginAnimation(p, a, HandoffBehavior.SnapshotAndReplace);
            Kick(sec + delay + .1);
        }
        public static AnimationClock Clock(double from, double to, double sec, IEasingFunction ease, double delay)
        {
            var a = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(sec + delay) }; // holds the start value through the delay
            a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero))); a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(delay)))); a.KeyFrames.Add(new EasingDoubleKeyFrame(to, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(sec + delay)), ease)); return a.CreateClock();
        }
        public static void Colour(SolidColorBrush b, Color to, double sec = .22)
        {
            b.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation { To = to, Duration = TimeSpan.FromSeconds(Reduced ? .01 : sec) });
        }

        /// <summary>Scale + translate pair used by everything that moves.</summary>
        public static Xf Rig(UIElement e, double ox = .5, double oy = .5)
        {
            var x = Get(e); if (x != null) return x;
            x = new Xf(); var g = new TransformGroup(); g.Children.Add(x.S); g.Children.Add(x.T);
            e.RenderTransform = g; e.RenderTransformOrigin = new Point(ox, oy); e.SetValue(XfProperty, x); return x;
        }
        static readonly DependencyProperty XfProperty = DependencyProperty.RegisterAttached("Xf", typeof(Xf), typeof(Motion));
        static Xf Get(UIElement e) { return (Xf)e.GetValue(XfProperty); }
        public static void Scale(UIElement e, double k, double sec, IEasingFunction ease = null, double delay = 0, double? from = null)
        {
            var x = Rig(e); To(x.S, ScaleTransform.ScaleXProperty, k, sec, ease, delay, from); To(x.S, ScaleTransform.ScaleYProperty, k, sec, ease, delay, from);
        }
        public static void Rise(UIElement e, double delay, double dy = 30)
        {
            var x = Rig(e);
            To(e, UIElement.OpacityProperty, 1, .38, null, delay, 0);
            To(x.T, TranslateTransform.YProperty, 0, .75, Soft, delay, dy);
            To(x.S, ScaleTransform.ScaleXProperty, 1, .75, Soft, delay, .965);
            To(x.S, ScaleTransform.ScaleYProperty, 1, .75, Soft, delay, .965);
        }
    }
    public class Xf { public ScaleTransform S = new ScaleTransform(1, 1); public TranslateTransform T = new TranslateTransform(); }
}
