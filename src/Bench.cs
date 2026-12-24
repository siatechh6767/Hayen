using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace Hayen
{
    /// <summary>--bench=file: plays the main animations and writes frame times. Switches turn single costs off to compare.</summary>
    public static class Bench
    {
        public static string File; public static HashSet<string> Off = new HashSet<string>();
        static readonly List<double> t = new List<double>(); static TimeSpan last;
        static void Frame(object s, EventArgs e) { var n = ((RenderingEventArgs)e).RenderingTime; if (n == last) return; if (last != TimeSpan.Zero) t.Add((n - last).TotalMilliseconds); last = n; }
        public static async Task Run(IEnumerable<KeyValuePair<string, Action>> steps)
        {
            var o = new List<string> { "tier " + (RenderCapability.Tier >> 16) + "  off: " + string.Join(",", Off) }; var p = System.Diagnostics.Process.GetCurrentProcess();
            foreach (var s in steps)
            {
                await Task.Delay(500); t.Clear(); last = TimeSpan.Zero; p.Refresh(); var cpu = p.TotalProcessorTime; CompositionTarget.Rendering += Frame; s.Value(); await Task.Delay(1000); CompositionTarget.Rendering -= Frame; p.Refresh();
                if (t.Count == 0) continue; var q = t.OrderBy(x => x).ToList();
                o.Add(string.Format("{0,-10} fps {1,5:0}  median {2,5:0.0}  p95 {3,5:0.0}  worst {4,5:0}  >25ms {5,2}  cpu {6,4:0}%", s.Key, 1000 / t.Average(), q[q.Count / 2], q[(int)(q.Count * .95)], q.Last(), t.Count(x => x > 25), (p.TotalProcessorTime - cpu).TotalMilliseconds / 10));
            }
            System.IO.File.WriteAllLines(File, o); Application.Current.Shutdown();
        }
    }
}
