using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// Corsair has two protocols. Classic (Nightsword, wired Ironclaw): one feature report each way. Bragi (Scimitar RGB Elite, Ironclaw Wireless): messages, answered on the same interface.
    /// DPI goes to the live setting in both and is gone when the mouse loses power; the stored profiles hold buttons and lighting too and are never written.
    /// A new polling rate makes these mice leave and come back on USB, so it is shown only.
    /// </summary>
    public static class CorsairMakers
    {
        public const string Url = "https://www.corsair.com/us/en/s/icue";
        public static readonly Maker[] List =
        {
            new Maker { Owns = d => d.Vendor == 0x1B1C && (d.Product == 0x1B5C || d.Product == 0x1B5D) && d.Page == 0xFFC2 && d.Usage == 4 && d.Feature == 65, Air = d => false, Open = (b, d) => new CorsairClassic(b, d) }, // usage 3 of the same page never answers
            new Maker { Owns = d => d.Vendor == 0x1B1C && d.Page == 0xFF42 && (d.Product == 0x1BE3 ? d.Usage == 1 && d.Input == 129 && d.Output == 129 : (d.Product == 0x1B4C || Receiver(d)) && d.Input == 65 && d.Output == 65), Air = Receiver, Open = (b, d) => new CorsairBragi(b, d) }, // a second interface has the same page but takes no output
        };
        static bool Receiver(Device d) { return d.Product == 0x1B66 || d.Product == 0x1BDC; }
    }

    public class CorsairClassic : MakerMouse
    {
        public CorsairClassic(IBus bus, Device d) : base(bus, d, false) { }
        protected override string Name { get { return dev.Product == 0x1B5C ? "Corsair Nightsword RGB" : "Corsair Ironclaw RGB"; } } protected override string Url { get { return CorsairMakers.Url; } }
        /// <summary>0E reads, 07 changes. Only the mouse block (13) is ever changed, and there only the lift height (03), angle snap (04) and a DPI stage (D1 and up; D0 is the held sniper button).</summary>
        void Send(params byte[] c)
        {
            if (!(c[0] == 0x0E || c[0] == 7 && c[1] == 0x13 && (c[2] == 3 || c[2] == 4 || c[2] > 0xD0 && c[2] <= 0xD5) && c[3] == 0)) throw new Exception("Command not allowed");
            var q = new byte[65]; c.CopyTo(q, 1); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); Settle.For(20);
        }
        /// <summary>The answer repeats the first four bytes; anything else is a leftover of an earlier request. The result has no report number.</summary>
        byte[] Ask(byte field, byte part = 0) { for (int i = 0; i < 3; i++) { Send(0x0E, field, part, 0); var r = new byte[65]; if (pipe.GetFeature(r) && r[1] == 0x0E && r[2] == field && r[3] == part && r[4] == 0) return r.Skip(1).ToArray(); } throw new Exception("마우스 응답 없음"); }
        int stage, lift;
        protected override MouseProfile Values()
        {
            var id = Ask(1); if ((id[14] | id[15] << 8) != dev.Product) throw new Refused(); int ms = id[16]; if (ms != 1 && ms != 2 && ms != 4 && ms != 8) throw new Refused();
            var d = Ask(0x13, 2); stage = d[4]; X = d[5] << 8 | d[6]; Y = d[7] << 8 | d[8]; if (stage > 5 || X < 1 || X > 18000 || Y < 1 || Y > 18000) throw new Refused();
            lift = Ask(0x13, 3)[4]; bool known = lift == 1 || lift == 3 || lift == 5; // 1 to 5; between the three named heights nothing is offered, so that calibration stays
            var p = new MouseProfile { DPI = X, Polling = 1000 / ms, LOD = known ? lift / 2 : 0 };
            Describe("corsair-" + dev.Product.ToString("x4"), false, Steps(100, 18000, 50), new int[0], p.Polling, known ? new[] { "Low", "Medium", "High" } : null, null, false, "바꾼 DPI는 마우스 전원을 끄면 원래 값으로 돌아갑니다.");
            int snap = -1; try { snap = Ask(0x13, 4)[4]; } catch (Exception) { } Offer("snap", snap, Extra.OffOn, v => Send(7, 0x13, 4, 0, (byte)v, 5)); return p; // iCUE's own message ends in 5
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI)
            {
                if (stage == 0) throw new Exception("장치 값이 바뀌었습니다. 현재 값을 다시 읽으세요."); // the sniper button is being held
                var s = Ask(0x13, (byte)(0xD0 | stage)); if ((s[5] << 8 | s[6]) != now.DPI) throw new Exception("장치 값이 바뀌었습니다. 현재 값을 다시 읽으세요.");
                byte l = (byte)w.DPI, h = (byte)(w.DPI >> 8); Send(7, 0x13, (byte)(0xD0 | stage), 0, 0, l, h, l, h, s[9], s[10], s[11]); // read high byte first, written low byte first; without the colour it would be cleared
            }
            if (Info.Lods != null && w.LOD != now.LOD) Send(7, 0x13, 3, 0, (byte)(w.LOD * 2 + 1));
        }
    }

    public class CorsairBragi : MakerMouse
    {
        readonly bool elite, air; int slot, mode;
        public CorsairBragi(IBus bus, Device d) : base(bus, d, true) { elite = d.Product == 0x1BE3; air = d.Product == 0x1B66 || d.Product == 0x1BDC; }
        protected override string Name { get { return elite ? "Corsair Scimitar RGB Elite" : "Corsair Ironclaw RGB Wireless"; } } protected override string Url { get { return CorsairMakers.Url; } }
        /// <summary>08 with the slot, then 2 to read or 1 to change, then the property. Slot 0 is what hangs on the cable; a receiver passes the others on. The answer has slot, command, status and value.</summary>
        int Ask(int to, byte property) { return Go(to, 2, property, 0); }
        void Set(byte property, int v) { if (!elite || property != 0x21 && property != 0x22 && property != 6 && property != 7) throw new Exception("Command not allowed"); Go(0, 1, property, v); }
        /// <summary>0F is the level in tenths of a percent, 10 the state: 1 charging, 2 on battery, 3 full. The Scimitar has no battery.</summary>
        public override Power Battery()
        {
            if (elite) return null; int v = Go(slot, 2, 0x0F, 0, 300); if (v < 0 || v > 1000) return null; bool? on = null; try { int c = Go(slot, 2, 0x10, 0, 200); if (c > 0 && c < 4) on = c == 1; } catch { } return Power.Of((v + 5) / 10, on);
        }
        int Go(int to, byte command, byte property, int v, int ms = 1000)
        {
            var q = new byte[dev.Output]; q[1] = (byte)(8 | to); q[2] = command; q[3] = property; q[5] = (byte)v; q[6] = (byte)(v >> 8); pipe.Write(q);
            var r = Wait(ms, x => (x[1] & 7) == to && x[2] == command); if (r[3] != 0) throw new Refused(); return r[4] | r[5] << 8 | r[6] << 16 | r[7] << 24;
        }
        /// <summary>The Ironclaw among the devices paired to a receiver, which may also carry a keyboard.</summary>
        int Find()
        {
            int bits; try { bits = Ask(0, 0x36); } catch (Refused) { bits = 2; } if ((bits & 0xFE) == 0) throw new Exception("마우스 응답 없음");
            for (int i = 1; i < 8; i++) if ((bits >> i & 1) == 1) try { if (Ask(i, 0x12) == 0x1B4C) return i; } catch (Refused) { }
            throw new Refused();
        }
        protected override MouseProfile Values()
        {
            slot = air ? Find() : 0; if (!air && Ask(0, 0x12) != dev.Product) throw new Refused(); mode = Ask(slot, 3); if (mode != 1 && mode != 2) throw new Refused();
            X = Ask(slot, 0x21); Y = Ask(slot, 0x22); if (X < 100 || X > 18000 || Y < 100 || Y > 18000) throw new Refused(); int z = Ask(slot, 1); if (z < 1 || z > 7) throw new Refused();
            var p = new MouseProfile { DPI = X, Polling = 1000 / 8 << z - 1 }; int h = elite ? Ask(slot, 6) - 2 : -1; bool high = h >= 0 && h < 3; if (high) p.LOD = h;
            // mode 2: iCUE is driving the mouse. The Ironclaw takes changes only in that mode or through its stored profile, so it is shown only.
            Describe("corsair-" + dev.Product.ToString("x4"), elite, Steps(100, 18000, 50), new int[0], p.Polling, high ? new[] { "Low", "Medium", "High" } : null, null, !elite || mode != 1, elite && mode == 1 ? "바꾼 DPI는 마우스 전원을 끄면 원래 값으로 돌아갑니다." : null);
            if (elite) { int snap = -1; try { snap = Ask(slot, 7); } catch (Exception) { } Offer("snap", snap, Extra.OffOn, v => Set(7, v)); } return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now) { if (w.DPI != now.DPI) { Set(0x21, w.DPI); Set(0x22, w.DPI); } if (Info.Lods != null && w.LOD != now.LOD) Set(6, w.LOD + 2); }
    }

    /// <summary>Simulated Corsair mice. Log holds what was sent, without the report number.</summary>
    public class SimCorsair : IFake
    {
        public int Pid = 0x1B5C, Stage = 2, Lift = 3, Ms = 1, Rate = 4, Mode = 1, Slots = 0x06, X = 800, Y = 800, Cell = 824, Plug = 2, Snap = 1; public bool On = true, Deaf, Junk; public int[] Dpi = { 400, 600, 800, 1600, 3200, 6400 }; public byte[][] Colours = Enumerable.Range(0, 6).Select(i => new byte[] { (byte)(i + 1), (byte)(i + 11), (byte)(i + 21) }).ToArray(); public List<string> Log = new List<string>();
        bool Classic { get { return Pid == 0x1B5C || Pid == 0x1B5D; } } bool Air { get { return Pid == 0x1B66 || Pid == 0x1BDC; } } int Size { get { return Pid == 0x1BE3 ? 129 : 65; } }
        public Device Device { get { return new Device { Path = "sim-corsair", Name = "Corsair", Vendor = 0x1B1C, Product = Pid, Page = Classic ? 0xFFC2 : 0xFF42, Usage = Classic ? 4 : 1, Feature = Classic ? 65 : 0, Input = Classic ? 0 : Size, Output = Classic ? 0 : Size }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimCorsair s; byte[] last = new byte[65]; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public bool GetFeature(byte[] b) { if (!s.On) return false; last.CopyTo(b, 0); return true; }
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 12)); if (!s.On || m.Length != 65) return false; int k = m[3] & 15;
                if (m[1] == 7) { if (s.Deaf || m[2] != 0x13) return true; if (m[3] == 3) s.Lift = m[5]; else if (m[3] == 4) s.Snap = m[5]; else if (m[3] >= 0xD0) { s.Dpi[k] = m[6] | m[7] << 8; s.Colours[k] = new[] { m[10], m[11], m[12] }; } return true; }
                var r = new byte[65]; Array.Copy(m, r, 5); int v = s.Dpi[s.Junk ? 0 : s.Stage];
                if (m[2] == 1) { r[13] = 0x1C; r[14] = 0x1B; r[15] = (byte)s.Pid; r[16] = (byte)(s.Pid >> 8); r[17] = (byte)(s.Junk ? 0 : s.Ms); }
                else if (m[3] == 2) { r[5] = (byte)s.Stage; r[6] = r[8] = (byte)(v >> 8); r[7] = r[9] = (byte)v; } else if (m[3] == 3) r[5] = (byte)s.Lift; else if (m[3] == 4) r[5] = (byte)s.Snap; else if (m[3] >= 0xD0) { v = s.Dpi[k]; r[6] = r[8] = (byte)(v >> 8); r[7] = r[9] = (byte)v; s.Colours[k].CopyTo(r, 10); } last = r; return true;
            }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 6)); if (!s.On || m.Length != s.Size || (m[1] & 8) == 0) return; var r = new byte[s.Size]; q.Enqueue(new byte[s.Size]); int to = m[1] & 7, a = m[3], v = m[5] | m[6] << 8; r[1] = (byte)to; r[2] = m[2]; r[3] = 0;
                bool mouse = to == (s.Air ? 2 : 0), set = m[2] == 1; if (s.Air && to != 0 && (s.Slots >> to & 1) == 0) return;
                if (a == 0x36 && s.Air && to == 0) v = s.Slots; else if (a == 0x12) v = mouse ? s.Air ? 0x1B4C : s.Pid : 0x1B00; else if (!mouse) r[3] = 5;
                else if (set) { if (a != 0x21 && a != 0x22 && a != 6 && a != 7) r[3] = 3; else if (a > 7 && (v < 100 || v > 18000)) r[3] = 1; else if (!s.Deaf) { if (a == 0x21) s.X = v; else if (a == 0x22) s.Y = v; else if (a == 7) s.Snap = v; else s.Lift = v; } v = 0; }
                else v = a == 1 ? s.Junk ? 0 : s.Rate : a == 3 ? s.Mode : a == 6 ? s.Lift : a == 7 ? s.Snap : a == 0x21 ? s.X : a == 0x22 ? s.Y : a == 0x0F ? s.Cell : a == 0x10 ? s.Plug : 0; r[4] = (byte)v; r[5] = (byte)(v >> 8); q.Enqueue(r);
            }
        }
    }
}
