using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// Mice on the GearHub (qmk.top) platform, vendor 3151: Attack Shark R2, R3 and X3 Pro, AJAZZ AJ159 Apex and AJ179 PRO, Lingbao M5 Pro, and with a newer chip Xinmeng M3.
    /// The USB numbers only tell the kind of link; the mouse itself says which model it is, and models not in the table are left alone. Angry Miao shares two of the numbers and has its own driver.
    /// </summary>
    public static class GearHubMakers
    {
        static readonly int[] Usb = { 0x402D, 0x5007, 0x4026, 0x5043, 0x5045 }, Bluetooth = { 0x402C, 0x503C };
        static bool Miao(Device d) { string n = d.Name.ToLowerInvariant().Replace(" ", ""); return n.Contains("angrymiao") || n.Contains("aminfinity"); }
        public static readonly Maker[] List = { new Maker { Owns = d => d.Vendor == 0x3151 && !Miao(d) && (Usb.Contains(d.Product) && d.Page == 0xFFFF && d.Usage == 2 && d.Feature == 65 || Bluetooth.Contains(d.Product) && d.Page == 0xFF55 && d.Usage == 0x202 && d.Input == 66 && d.Output == 66), Air = d => d.Product != 0x4026 && d.Product != 0x5043, Open = (b, d) => new GearHubMouse(b, d) } };
    }

    public class GearHubMouse : MakerMouse
    {
        class Model { public string Name; public bool High, Safe, View; public int Max; }
        static Model M(string name, bool high, bool safe = false, bool view = false) { return new Model { Name = name, High = high, Max = high ? 42000 : 26000, Safe = safe, View = view }; }
        // number the mouse gives for itself. High: PAW3950 sensor, otherwise PAW3395. The ones to view only are known from a product list, not from a real mouse.
        static readonly Dictionary<int, Model> Models = new Dictionary<int, Model> { { 2285, M("Lingbao M5 Pro", false) }, { 1893, M("Attack Shark R2", true, true) }, { 3009, M("Attack Shark R2", true, false, true) }, { 1643, M("Attack Shark R3", false) }, { 3485, M("Attack Shark R3", false, false, true) }, { 3309, M("Attack Shark R3", true, false, true) }, { 3310, M("Attack Shark R3", true, false, true) }, { 1660, M("Attack Shark X3 Pro", false) }, { 1755, M("AJAZZ AJ159 Apex", true) }, { 1851, M("AJAZZ AJ179 PRO", false) } };
        static readonly Model M3 = new Model { Name = "Xinmeng M3", Safe = true, Max = 24000 };
        static readonly int[] Rates = { 125, 250, 500, 1000, 2000, 4000, 8000 }, Codes = { 8, 4, 2, 1, 132, 130, 129 };
        public static int Pace = 1; // tests set 0
        readonly bool air, tooth, late; bool chosen; Model me;
        public GearHubMouse(IBus bus, Device d) : base(bus, d, d.Page == 0xFF55) { tooth = d.Page == 0xFF55; air = d.Product == 0x402D || d.Product == 0x5007 || d.Product == 0x5045; late = d.Product == 0x5043 || d.Product == 0x5045 || d.Product == 0x503C; }
        protected override string Name { get { return me == null ? "GearHub" : me.Name; } } protected override string Url { get { return Name.StartsWith("Attack") ? "https://attackshark.com/" : Name.StartsWith("AJAZZ") ? "https://www.a-jazz.com/" : "https://qmk.top/"; } }
        /// <summary>The receiver is told which mouse to pass messages to; that is taken back here. The oldest receiver has no known way to do so.</summary>
        public override void Dispose() { try { if (chosen && dev.Product != 0x402D) Raw(0xF6, 0); } catch (Exception) { } base.Dispose(); }

        static void Nap(int ms) { Thread.Sleep(ms * Pace); }
        void Raw(params byte[] b) { var q = new byte[65]; b.CopyTo(q, 1); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); }
        byte[] Got() { var r = new byte[65]; if (!pipe.GetFeature(r)) throw new Exception("마우스 응답 없음"); return r.Skip(1).ToArray(); }
        int cell;
        /// <summary>A receiver tells the level with its state, which every reading asks for. Over Bluetooth there is a message for it. On the cable, and about charging, nothing is known.</summary>
        public override Power Battery()
        {
            if (air) return Power.Of(cell); if (!tooth) return null;
            var q = new byte[dev.Output]; q[0] = 6; q[1] = 0x77; pipe.Write(q); var r = Wait(500, x => x[0] == 6 && (x[1] == 0x77 || x[1] == 0x88)); return r[1] == 0x88 ? null : Power.Of(r[2]); // 88: asleep
        }
        /// <summary>State of the receiver: byte 0 is 1 when an answer waits, byte 5 is 1 when it takes a message, byte 2 is the battery of the mouse, byte 4 is not 0 while the mouse is away.</summary>
        void Ready(int place) { for (int i = 0; i < 8; i++) { Nap(100); Raw(0xF7); Nap(10); var s = Got(); if (s[4] != 0) break; if (s[place] == 1) { cell = s[2]; return; } } throw new Exception("마우스 응답 없음"); }
        void Send(byte[] b)
        {
            var ok = late ? new byte[] { 0x8F, 0x9F, 0x90, 8, 0x10, 4, 6, 7, 0x12, 0x13 } : new byte[] { 0x8F, 0xD3, 0xD4, 0x53, 0x54 }; if (!ok.Contains(b[0])) throw new Exception("Command not allowed"); b[7] = (byte)(255 - b.Take(7).Sum(x => x));
            if (tooth) { var q = new byte[dev.Output]; q[0] = 6; q[1] = 0x55; b.CopyTo(q, 2); pipe.Write(q); return; }
            if (air) { if (!chosen) { chosen = true; Raw(0xF6, 5); Nap(50); } Ready(5); } Raw(b);
        }
        /// <summary>An answer starts with the command. Zeros, or the question itself coming back, mean it was not understood.</summary>
        byte[] Ask(byte command, byte arg = 0)
        {
            bool heard = false;
            for (int i = 0; i < 3; i++)
            {
                var b = new byte[64]; b[0] = command; b[1] = arg; Send(b); byte[] r;
                if (tooth) r = Wait(3000, x => x[0] == 6 && x[1] == 0x55 && x[2] == command).Skip(2).Take(64).ToArray(); else { if (air) { Ready(0); Raw(0xFC); } Nap(late ? 25 : 10); r = Got(); }
                if (r[0] == command && !r.SequenceEqual(b)) return r; heard |= r.Any(x => x != 0); Nap(50);
            }
            if (heard) throw new Refused(); throw new Exception("마우스 응답 없음");
        }
        static int Two(byte[] b, int at) { return b[at] | b[at + 1] << 8; }
        byte[] table, options;
        protected override MouseProfile Values()
        {
            var id = Ask(0x8F); int n = id[1] | id[2] << 8 | id[3] << 16 | id[4] << 24; Model m = late && n == 3854 ? M3 : null; if (!late) Models.TryGetValue(n, out m); me = m; if (m == null) throw new Refused();
            options = Ask(late ? (byte)0x9F : (byte)0xD3); int slot = late ? options[8] : 0; if (slot > 7) throw new Refused(); table = Ask(late ? (byte)0x90 : (byte)0xD4, (byte)slot); int act = table[2]; if (late && table[1] != slot || table[3] < 1 || table[3] > 8 || act >= table[3]) throw new Refused();
            X = Two(table, 8 + 2 * act); Y = Two(table, 24 + 2 * act); if (X < 50 || X > m.Max || Y < 50 || Y > m.Max) throw new Refused(); int r = Array.IndexOf(Codes, (int)options[late ? 15 : 9]); if (r < 0) throw new Refused(); var p = new MouseProfile { DPI = X, Polling = Rates[r] };
            string[] lods = late ? null : m.High ? new[] { "0.7 mm", "1 mm", "2 mm" } : new[] { "1 mm", "2 mm" }; if (!late && options[52] < lods.Length) p.LOD = options[52]; else lods = null;
            Describe("gearhub-" + n + (tooth ? "b" : ""), m.Safe, Steps(50, m.Max, 50), tooth ? new int[0] : Rates.Where(v => v <= (late || !air ? 1000 : 8000)).ToArray(), p.Polling, lods, null, m.View); // over Bluetooth the rate is stored but not what the link runs at
            // no click delay at all is only offered to a mouse that has it. Each link has its own sleep time: this is the one in use
            int f = options[late ? 9 : 10]; Offer("debounce", f, Extra.Range(late || f > 0 ? 1 : 0, 10), v => { if (late) One(4, v); else Keep(o => o[10] = (byte)v); });
            Offer("ripple", late ? options[18] : options[12] >> 2 & 1, Extra.OffOn, v => { if (late) One(0x13, v); else Keep(o => o[12] = (byte)(o[12] & ~4 | v << 2)); }); Offer("snap", options[late ? 17 : 53], Extra.OffOn, v => { if (late) One(0x12, v); else Keep(o => o[53] = (byte)v); });
            int at = late ? tooth ? 13 : 11 : tooth ? 40 : 44; Offer("sleep", Two(options, at), new[] { 0, 15, 30, 60, 120, 300, 600, 1800 }, v => { if (late) One((byte)(tooth ? 7 : 6), v & 255, v >> 8); else Keep(o => { o[at] = (byte)v; o[at + 1] = (byte)(v >> 8); }); }); return p;
        }
        void One(byte command, int v, int more = 0) { var b = new byte[64]; b[0] = command; b[1] = (byte)v; b[2] = (byte)more; Change(b); }
        /// <summary>Sends the options as they are now with one change in them.</summary>
        void Keep(Action<byte[]> change) { var o = new byte[64]; Array.Copy(options, 8, o, 8, 56); o[0] = 0x53; o[17] = 255; o[18] = 8; change(o); Change(o); options = o; } // the maker's program always sends 255 and 8 there
        void Change(byte[] b)
        {
            Send(b); if (tooth) { try { Wait(600 * Pace, x => x[0] == 6 && x[1] == 0x66); } catch (Exception) { } } // a receipt comes from the newer kind only
            Nap(late ? 80 : 50);
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { var b = (byte[])table.Clone(); b[0] = late ? (byte)0x10 : (byte)0x54; b[4] = b[5] = b[6] = 0; int at = 8 + 2 * b[2]; b[at] = b[at + 16] = (byte)w.DPI; b[at + 1] = b[at + 17] = (byte)(w.DPI >> 8); Change(b); } // the other steps and all colours go back as read
            if (late) { if (w.Polling != now.Polling) One(8, Codes[Array.IndexOf(Rates, w.Polling)]); return; }
            if (w.Polling == now.Polling && (Info.Lods == null || w.LOD == now.LOD)) return;
            Keep(o => { if (w.Polling != now.Polling) o[9] = (byte)Codes[Array.IndexOf(Rates, w.Polling)]; if (Info.Lods != null) o[52] = (byte)w.LOD; });
        }
    }

    /// <summary>Simulated GearHub mouse on any link. Dpi and Opt are its two settings blocks as they are answered.</summary>
    public class SimGearHub : IFake
    {
        public int Pid = 0x402D, Id = 1893, Cell = 80; public string Usb = "2.4G Wireless Receiver"; public bool On = true, Deaf, Chosen, Mute; public List<string> Log = new List<string>(); public byte[] Dpi = new byte[64], Opt = new byte[64], New = { 5, 77, 0x2C, 1, 60, 0, 0, 77, 0, 1 }; // New: bytes 9 to 18 of the later kind
        public bool Tooth { get { return Pid == 0x402C || Pid == 0x503C; } } public bool Relay { get { return Pid == 0x402D || Pid == 0x5007 || Pid == 0x5045; } } public bool Late { get { return Pid >= 0x5030; } }
        public SimGearHub() { Dpi[2] = 1; Dpi[3] = 6; var v = new[] { 400, 800, 1600, 3200, 6400, 26000 }; for (int i = 0; i < 6; i++) { Dpi[8 + 2 * i] = Dpi[24 + 2 * i] = (byte)v[i]; Dpi[9 + 2 * i] = Dpi[25 + 2 * i] = (byte)(v[i] >> 8); } for (int i = 40; i < 64; i++) Dpi[i] = (byte)(i * 3); for (int i = 8; i < 64; i++) Opt[i] = (byte)(i + 100); Opt[9] = 1; Opt[17] = 255; Opt[18] = 8; Opt[52] = 1; Opt[53] = 0; }
        public Device Device { get { return Tooth ? new Device { Path = "sim-gearhub", Name = Usb, Vendor = 0x3151, Product = Pid, Page = 0xFF55, Usage = 0x202, Input = 66, Output = 66 } : new Device { Path = "sim-gearhub", Name = Usb, Vendor = 0x3151, Product = Pid, Page = 0xFFFF, Usage = 2, Feature = 65 }; } }
        public IPipe Open() { return new P { s = this }; }
        byte[] Answer(byte[] b)
        {
            var r = new byte[64]; if (b[7] != (byte)(255 - b.Take(7).Sum(x => x)) || Mute) return Late ? (byte[])b.Clone() : r; int c = b[0];
            if (c == 0x8F) { r[0] = 0x8F; r[1] = (byte)Id; r[2] = (byte)(Id >> 8); } else if (c == (Late ? 0x90 : 0xD4)) { r = (byte[])Dpi.Clone(); r[0] = b[0]; r[1] = b[1]; } else if (c == (Late ? 0x9F : 0xD3)) { r = (byte[])Opt.Clone(); r[0] = b[0]; if (Late) { r[8] = 2; New.CopyTo(r, 9); r[15] = Opt[9]; } }
            else if (c == (Late ? 0x10 : 0x54)) { if (!Deaf && b[1] == (Late ? 2 : 0)) { Dpi = (byte[])b.Clone(); } } else if (c == (Late ? 8 : 0x53)) { if (!Deaf) { if (Late) Opt[9] = b[1]; else Opt = (byte[])b.Clone(); } } else if (Late && (c == 4 || c == 6 || c == 7 || c == 0x12 || c == 0x13)) { if (!Deaf) { if (c == 4) New[0] = b[1]; else if (c == 0x12) New[8] = b[1]; else if (c == 0x13) New[9] = b[1]; else { New[c == 6 ? 2 : 4] = b[1]; New[c == 6 ? 3 : 5] = b[2]; } } } else return Late ? (byte[])b.Clone() : r; return r;
        }
        class P : IPipe
        {
            public SimGearHub s; readonly Queue<byte[]> q = new Queue<byte[]>(); byte[] last = new byte[64], held; int slow = 1; public void Dispose() { }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public void Write(byte[] m) { if (!s.Tooth || m.Length != 66 || m[0] != 6 || m[1] != 0x55 && m[1] != 0x77) throw new Exception("bad report"); if (m[1] == 0x77) { s.Log.Add(BitConverter.ToString(m, 0, 12)); if (s.On) { var e = new byte[66]; e[0] = 6; e[1] = 0x77; e[2] = (byte)s.Cell; q.Enqueue(new byte[66]); q.Enqueue(e); } return; } s.Log.Add(BitConverter.ToString(m, 2, 12)); if (!s.On) return; var b = m.Skip(2).ToArray(); var a = s.Answer(b); var r = new byte[66]; r[0] = 6; r[1] = b[0] < 0x80 ? (byte)0x66 : (byte)0x55; a.CopyTo(r, 2); q.Enqueue(new byte[66]); q.Enqueue(r); }
            public bool GetFeature(byte[] b) { if (s.Tooth || b.Length != 65 || !s.Relay && !s.On) return false; last.CopyTo(b, 1); return true; }
            public bool SetFeature(byte[] m)
            {
                if (s.Tooth || m.Length != 65 || m[0] != 0 || !s.Relay && !s.On) return false; var b = m.Skip(1).ToArray(); if (!s.Relay) { s.Log.Add(BitConverter.ToString(b, 0, 12)); last = s.Answer(b); return true; }
                if (b[0] == 0xF6) { s.Chosen = b[1] == 5; s.Log.Add(BitConverter.ToString(b, 0, 2)); } else if (b[0] == 0xF7) { last = new byte[64]; last[0] = (byte)(held != null ? 1 : 0); last[2] = (byte)s.Cell; last[4] = (byte)(s.On ? 0 : 1); last[5] = (byte)(slow-- > 0 ? 0 : 1); } else if (b[0] == 0xFC) { last = held ?? new byte[64]; held = null; }
                else { s.Log.Add(BitConverter.ToString(b, 0, 12)); if (s.Chosen && s.On) { var a = s.Answer(b); held = b[0] >= 0x80 ? a : null; } slow = 1; } return true;
            }
        }
    }
}
