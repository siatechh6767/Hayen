using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>Angry Miao Infinity .100 on its cable, receiver or Bluetooth. Two of its USB numbers are shared with the GearHub mice, so the product name has to match as well, and then the number the mouse gives for itself.</summary>
    public static class AngryMiaoMakers
    {
        static bool Named(Device d) { string n = d.Name.ToLowerInvariant().Replace(" ", ""); return n.Contains("angrymiao") || n.Contains("aminfinity"); }
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x3151 && Named(d) && ((d.Product == 0x402A || d.Product == 0x5007) && d.Page == 0xFFFF && d.Usage == 2 && d.Feature == 65 || d.Product == 0x402C && d.Page == 0xFF55 && d.Usage == 0x202 && d.Input == 66 && d.Output == 66), Air = d => d.Product != 0x402A, Open = (b, d) => new AngryMiaoMouse(b, d) } };
    }

    public class AngryMiaoMouse : MakerMouse
    {
        static readonly int[] Rates = { 125, 250, 500, 1000, 2000, 4000, 8000 }, Codes = { 8, 4, 2, 1, 132, 130, 129 };
        public static int Pace = 1; // tests set 0
        readonly bool air, tooth; bool chosen, brief;
        public AngryMiaoMouse(IBus bus, Device d) : base(bus, d, d.Page == 0xFF55) { tooth = d.Page == 0xFF55; air = d.Product == 0x5007; }
        protected override string Name { get { return "Angry Miao Infinity .100"; } } protected override string Url { get { return "https://ammaster.angrymiao.com/"; } }
        public override void Dispose() { try { if (chosen) Raw(0xF6, 0); } catch (Exception) { } base.Dispose(); } // the receiver is let go again

        static void Nap(int ms) { Thread.Sleep(ms * Pace); }
        void Raw(params byte[] b) { var q = new byte[65]; b.CopyTo(q, 1); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); }
        byte[] Got() { var r = new byte[65]; if (!pipe.GetFeature(r)) throw new Exception("마우스 응답 없음"); return r.Skip(1).ToArray(); }
        /// <summary>State of the receiver: byte 0 is 1 when an answer waits, byte 5 is 1 when it takes a message, byte 4 is not 0 while the mouse is away.</summary>
        void Ready(int place) { for (int i = 0; i < (brief ? 3 : 8); i++) { Nap(100); Raw(0xF7); Nap(10); var s = Got(); if (s[4] != 0) break; if (s[place] == 1) return; } throw new Exception("마우스 응답 없음"); }
        void Send(byte[] b)
        {
            if (!new byte[] { 0x8F, 0xD3, 0xD4, 0xD6, 0x53, 0x54 }.Contains(b[0])) throw new Exception("Command not allowed"); b[7] = (byte)(255 - b.Take(7).Sum(x => x));
            if (tooth) { var q = new byte[dev.Output]; q[0] = 6; q[1] = 0x55; b.CopyTo(q, 2); pipe.Write(q); return; }
            if (air) { chosen = true; Raw(0xF6, 5); Nap(50); Ready(5); Raw(0xFE, 0x40); Nap(10); } Raw(b); // choose the mouse, then say how long the message is
        }
        byte[] Ask(byte command)
        {
            bool heard = false;
            for (int i = 0; i < (brief ? 1 : 3); i++)
            {
                var b = new byte[64]; b[0] = command; Send(b); byte[] r;
                if (tooth) r = Wait(brief ? 450 : 2000, x => x[0] == 6 && x[1] == 0x55 && x[2] == command).Skip(2).Take(64).ToArray(); else { if (air) { Ready(0); Raw(0xFC); } Nap(10); r = Got(); }
                if (r[0] == command && !r.SequenceEqual(b)) return r; heard |= r.Any(x => x != 0); Nap(100);
            }
            if (heard) throw new Refused(); throw new Exception("마우스 응답 없음");
        }
        /// <summary>D6: state (0 on battery, 1 charging, 2 full), whether the level is known, level. Asked once only, since the rest works without it.</summary>
        public override Power Battery() { brief = true; try { var r = Ask(0xD6); return r[2] == 0 ? null : Power.Of(r[3], r[1] > 2 ? (bool?)null : r[1] == 1); } finally { brief = false; } }
        static int Two(byte[] b, int at) { return b[at] | b[at + 1] << 8; }
        byte[] table, options;
        protected override MouseProfile Values()
        {
            var id = Ask(0x8F); if (Two(id, 1) != 2222 || Two(id, 3) != 0) throw new Refused(); table = Ask(0xD4); options = Ask(0xD3); int act = table[2]; if (table[3] < 1 || table[3] > 8 || act >= table[3]) throw new Refused();
            X = Two(table, 8 + 2 * act); Y = Two(table, 24 + 2 * act); int r = Array.IndexOf(Codes, (int)options[9]); if (X < 50 || X > 30000 || Y < 50 || Y > 30000 || r < 0 || options[52] > 2 || options[53] > 1 || options[63] > 1) throw new Refused();
            var p = new MouseProfile { DPI = X, Polling = Rates[r], LOD = options[52], Motion = options[63] == 1, Hyper = (options[12] & 1) == 1, Snap = options[53] == 1 };
            Describe("angrymiao-2222" + (tooth ? "b" : ""), false, Steps(50, 30000, 50), tooth ? new int[0] : Rates, p.Polling, new[] { "Low", "Medium", "High" }, Three); // over Bluetooth the rate is stored but not what the link runs at
            // the three links keep their own copy of the click filter. Only when they agree is there one value to show
            int f = Array.IndexOf(Filter(p.Polling), options[10]); if (f >= 0 && options[61] == options[10] && options[62] == Filter(1000)[f]) Offer("debounce", 30 - 5 * f, Extra.Range(0, 30, 5), v => Keep(o => { int i = 6 - v / 5; o[10] = o[61] = Filter(Rates[Array.IndexOf(Codes, (int)o[9])])[i]; o[62] = Filter(1000)[i]; }));
            int at = tooth ? 40 : 44, rest = Two(options, at); Offer("sleep", rest == 0xFFFF ? 0 : rest == 0 ? -1 : rest, new[] { 0, 15, 30, 60, 600, 1800, 3600 }, v => Keep(o => { int s = v == 0 ? 0xFFFF : v; o[at] = (byte)s; o[at + 1] = (byte)(s >> 8); })); return p; // each link has its own time: this is the one in use
        }
        /// <summary>Sends the options as they are now with one change in them.</summary>
        void Keep(Action<byte[]> change)
        {
            var o = new byte[64]; Array.Copy(options, 8, o, 8, 56); o[0] = 0x53; change(o); if (o.Skip(8).SequenceEqual(options.Skip(8))) return; Send(o); options = o; Nap(60);
        }
        /// <summary>The click filter is counted in reports, so the same delay is another number at 2000 Hz and up.</summary>
        static byte[] Filter(int hz) { return hz == 8000 ? new byte[] { 79, 63, 47, 31, 15, 7, 0 } : hz == 4000 ? new byte[] { 39, 31, 23, 15, 7, 3, 0 } : hz == 2000 ? new byte[] { 20, 16, 12, 8, 4, 2, 0 } : new byte[] { 10, 8, 6, 4, 3, 2, 0 }; }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { var b = (byte[])table.Clone(); b[0] = 0x54; b[1] = b[4] = b[5] = b[6] = 0; int at = 8 + 2 * b[2]; b[at] = b[at + 16] = (byte)w.DPI; b[at + 1] = b[at + 17] = (byte)(w.DPI >> 8); Send(b); Nap(60); }
            Keep(o =>
            {
                o[52] = (byte)w.LOD; if (w.Motion != now.Motion) o[63] = (byte)(w.Motion ? 1 : 0); if (w.Hyper != now.Hyper) o[12] ^= 1; if (w.Snap != now.Snap) o[53] = (byte)(w.Snap ? 1 : 0);
                if (Info.Rates.Length > 0 && w.Polling != now.Polling) { var f = Filter(now.Polling); int near = Enumerable.Range(0, 7).OrderBy(i => Math.Abs(f[i] - options[10])).First(); o[9] = (byte)Codes[Array.IndexOf(Rates, w.Polling)]; o[10] = o[61] = Filter(w.Polling)[near]; o[62] = Filter(1000)[near]; } // same step of the filter at the new rate, as the maker's program does
            });
        }
    }

    /// <summary>Simulated Infinity .100 on any link. Dpi and Opt are its two settings blocks as they are answered.</summary>
    public class SimAngryMiao : IFake
    {
        public int Pid = 0x5007, Id = 2222; public byte Cell = 82, Plug, Known = 1; public string Usb = "AM INFINITY 8K MOUSE"; public bool On = true, Deaf, Chosen, Sized; public List<string> Log = new List<string>(); public byte[] Dpi = new byte[64], Opt = new byte[64];
        bool Tooth { get { return Pid == 0x402C; } } bool Relay { get { return Pid == 0x5007; } }
        public SimAngryMiao() { Dpi[2] = 1; Dpi[3] = 4; var v = new[] { 400, 800, 1600, 3200, 6400, 12000, 26000, 30000 }; for (int i = 0; i < 8; i++) { Dpi[8 + 2 * i] = Dpi[24 + 2 * i] = (byte)v[i]; Dpi[9 + 2 * i] = Dpi[25 + 2 * i] = (byte)(v[i] >> 8); } for (int i = 40; i < 64; i++) Dpi[i] = (byte)(i * 3); for (int i = 8; i < 64; i++) Opt[i] = (byte)(i + 100); Opt[9] = 1; Opt[10] = Opt[61] = Opt[62] = 4; Opt[12] = 0; Opt[52] = 1; Opt[53] = 0; Opt[63] = 1; }
        public Device Device { get { return Tooth ? new Device { Path = "sim-angrymiao", Name = "AM INFINITY BT MOUSE", Vendor = 0x3151, Product = Pid, Page = 0xFF55, Usage = 0x202, Input = 66, Output = 66 } : new Device { Path = "sim-angrymiao", Name = Pid == 0x402A ? "Angry Miao Infinity" : Usb, Vendor = 0x3151, Product = Pid, Page = 0xFFFF, Usage = 2, Feature = 65 }; } }
        public IPipe Open() { return new P { s = this }; }
        byte[] Answer(byte[] b)
        {
            var r = new byte[64]; if (b[7] != (byte)(255 - b.Take(7).Sum(x => x))) return r; int c = b[0]; if (c == 0x8F) { r[0] = 0x8F; r[1] = (byte)Id; r[2] = (byte)(Id >> 8); } else if (c == 0xD4) { r = (byte[])Dpi.Clone(); r[0] = b[0]; } else if (c == 0xD3) { r = (byte[])Opt.Clone(); r[0] = b[0]; } else if (c == 0xD6) { r[0] = 0xD6; r[1] = Plug; r[2] = Known; r[3] = Cell; } else if (Deaf) return r; else if (c == 0x54) Dpi = (byte[])b.Clone(); else if (c == 0x53) Opt = (byte[])b.Clone(); return r;
        }
        class P : IPipe
        {
            public SimAngryMiao s; readonly Queue<byte[]> q = new Queue<byte[]>(); byte[] last = new byte[64], held; int slow = 1; public void Dispose() { }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public void Write(byte[] m) { if (!s.Tooth || m.Length != 66 || m[0] != 6 || m[1] != 0x55) throw new Exception("bad report"); s.Log.Add(BitConverter.ToString(m, 2, 12)); if (!s.On) return; var a = s.Answer(m.Skip(2).ToArray()); if (m[2] < 0x80) return; var r = new byte[66]; r[0] = 6; r[1] = 0x55; a.CopyTo(r, 2); q.Enqueue(new byte[66]); q.Enqueue(r); }
            public bool GetFeature(byte[] b) { if (s.Tooth || b.Length != 65 || !s.Relay && !s.On) return false; last.CopyTo(b, 1); return true; }
            public bool SetFeature(byte[] m)
            {
                if (s.Tooth || m.Length != 65 || m[0] != 0 || !s.Relay && !s.On) return false; var b = m.Skip(1).ToArray(); if (!s.Relay) { s.Log.Add(BitConverter.ToString(b, 0, 12)); last = s.Answer(b); return true; }
                if (b[0] == 0xF6) { s.Chosen = b[1] == 5; s.Sized = false; s.Log.Add(BitConverter.ToString(b, 0, 2)); } else if (b[0] == 0xFE) s.Sized = b[1] == 0x40; else if (b[0] == 0xF7) { last = new byte[64]; last[0] = (byte)(held != null ? 1 : 0); last[4] = (byte)(s.On ? 0 : 1); last[5] = (byte)(slow-- > 0 ? 0 : 1); } else if (b[0] == 0xFC) { last = held ?? new byte[64]; held = null; }
                else { s.Log.Add(BitConverter.ToString(b, 0, 12)); if (s.Chosen && s.Sized && s.On) { var a = s.Answer(b); held = b[0] >= 0x80 ? a : null; } s.Sized = false; slow = 1; } return true;
            }
        }
    }
}
