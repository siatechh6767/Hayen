using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// HyperX Pulsefire Haste (first generation) and Haste 2. The first takes 64-byte messages without a report number and never answers a change; it cannot tell its polling rate, so none is shown.
    /// Haste 2 numbers its reports by command, answers on the next number and confirms changes with report FF.
    /// </summary>
    public static class HyperXMakers
    {
        public const string Url = "https://hyperx.com/pages/ngenuity";
        public static readonly Maker[] List =
        {
            new Maker { Owns = d => (d.Vendor == 0x0951 && d.Product == 0x1727 || d.Vendor == 0x03F0 && (d.Product == 0x0F8F || d.Product == 0x048E || d.Product == 0x028E)) && d.Page == 0xFF00 && d.Usage == 1 && d.Input == 65 && d.Output == 65, Air = d => d.Product == 0x028E, Open = (b, d) => new HyperXHaste(b, d) },
            new Maker { Owns = d => d.Vendor == 0x03F0 && ((d.Product == 0x0AB8 || d.Product == 0x0BB8) && d.Page == 0xFF90 && d.Usage == 0xFF00 || (d.Product == 0x0D97 || d.Product == 0x0F98) && d.Page == 0xFF00 && d.Usage == 1) && d.Input == 64 && d.Output == 64, Air = d => d.Product == 0x0BB8 || d.Product == 0x0F98, Open = (b, d) => new HyperXHaste2(b, d) },
        };
    }

    public class HyperXHaste : MakerMouse
    {
        public HyperXHaste(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return dev.Product == 0x028E ? "HyperX Pulsefire Haste Wireless" : "HyperX Pulsefire Haste"; } } protected override string Url { get { return HyperXMakers.Url; } }
        /// <summary>53 reads, 51 reads the battery. D3 02 changes the DPI of one stage, D3 05 the lift height, DE 03 keeps the DPI settings only.</summary>
        void Send(params byte[] c) { if (!(c[0] == 0x53 || c[0] == 0x51 || c[0] == 0xD3 && (c[1] == 2 && c[2] < 5 || c[1] == 5) || c[0] == 0xDE && c[1] == 3)) throw new Exception("Command not allowed"); var q = new byte[65]; c.CopyTo(q, 1); pipe.Write(q); }
        /// <summary>Percent and a state: 0 on battery, 1 charging, 2 full on the cable. Only the wireless one has a battery.</summary>
        public override Power Battery() { if (dev.Product != 0x028E) return null; Send(0x51); var r = Wait(500, x => x[1] == 0x51); return Power.Of(r[5], r[6] < 3 ? r[6] == 1 : (bool?)null); }
        int stage;
        protected override MouseProfile Values()
        {
            Send(0x53); var r = Wait(500, x => x[1] == 0x53); stage = r[5]; if (stage > 4) throw new Refused(); X = Y = (r[13 + stage * 2] | r[14 + stage * 2] << 8) * 100; if (X < 200 || X > 16000) throw new Refused();
            int h = r[38]; bool high = h == 1 || h == 2; var p = new MouseProfile { DPI = X, LOD = high ? h - 1 : 0 }; Describe("hyperx-" + dev.Product.ToString("x4"), false, Steps(200, 16000, 100), new int[0], 0, high ? new[] { "1 mm", "2 mm" } : null); return p;
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            int v = w.DPI / 100; bool high = Info.Lods != null && w.LOD != now.LOD; byte h = (byte)(w.LOD + 1); if (w.DPI == now.DPI && !high) return;
            if (w.DPI != now.DPI) Send(0xD3, 2, (byte)stage, 2, (byte)v, (byte)(v >> 8)); if (high) Send(0xD3, 5, 0, 1, h, h); Send(0xDE, 3);
            for (int i = 0; i < 5; i++) { Settle.For(60); var r = Values(); if (r.DPI == w.DPI && (!high || r.LOD == w.LOD)) return; } // there is no answer to a change, only a moment until it shows
        }
    }

    public class HyperXHaste2 : MakerMouse
    {
        public HyperXHaste2(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return dev.Product == 0x0AB8 || dev.Product == 0x0BB8 ? "HyperX Pulsefire Haste 2 S" : "HyperX Pulsefire Haste 2 Wireless"; } } protected override string Url { get { return HyperXMakers.Url; } }
        void Send(byte command, byte sub, params byte[] v)
        {
            if (!(command == 0x10 && sub == 1 || command == 0x50 && sub == 2 || command == 0x52 && sub == 1 || (command == 0x32 || command == 0x36) && (sub == 1 || sub == 2))) throw new Exception("Command not allowed");
            var q = new byte[64]; q[0] = command; q[1] = sub; v.CopyTo(q, 2); pipe.Write(q); Settle.For(15);
        }
        byte[] Ask(byte command, byte sub, params byte[] v) { Send(command, sub, v); return Wait(600, x => x[0] == command + 1 && x[1] == sub); }
        /// <summary>Percent and a state: 0 on battery, 1 charging, 2 full; others are errors.</summary>
        public override Power Battery() { Send(0x50, 2); var r = Wait(480, x => x[0] == 0x51 && x[1] == 2); return Power.Of(r[2], r[3] < 3 ? r[3] == 1 : (bool?)null); }
        /// <summary>FF 01, twelve bytes of serial number, then the command, its second byte and 0 for done. The wired Haste 2 Wireless sometimes leaves it out.</summary>
        void Set(byte command, params byte[] v)
        {
            Send(command, 1, new byte[] { 1, 0 }.Concat(v).ToArray()); byte[] r; bool may = dev.Product == 0x0D97; // place 1 is the stored profile; the mouse uses it at once
            try { r = Wait(may ? 120 : 600, x => x[0] == 0xFF && x[1] == 1 && (x[14] == command || x[14] == command + 1) && x[15] == 1); } catch { if (may) return; throw; } if (r[16] != 0) throw new Refused();
        }
        static readonly int[] Rates = { 8000, 4000, 2000, 1000, 500, 250, 125 }; byte[] table, sensor;
        protected override MouseProfile Values()
        {
            if (Maker.Of(dev).Air(dev)) { byte[] on = null; try { on = Ask(0x52, 1); } catch { } if (on != null && on[2] != 1) throw new Exception("마우스 응답 없음"); } // the receiver knows whether the mouse is there
            var id = Ask(0x10, 1); if ((id[35] | id[36] << 8) != 0x03F0) throw new Refused();
            table = Ask(0x32, 2, 0).Skip(2).Take(28).ToArray(); int rate = Enumerable.Range(0, 7).Where(i => table[0] == 1 << i).DefaultIfEmpty(-1).First(), s = table[2]; if (rate < 0 || s > 4 || (table[1] >> s & 1) == 0) throw new Refused();
            X = Y = ((table[3 + s * 5] | table[4 + s * 5] << 8) + 1) * 50; if (X > 26000) throw new Refused(); sensor = Sensor(); bool high = sensor[3] == 0 || sensor[3] == 2;
            var p = new MouseProfile { DPI = X, Polling = Rates[rate], LOD = high ? sensor[3] / 2 : 0 }; Describe("hyperx-" + dev.Product.ToString("x4"), false, Steps(50, 26000, 50), new[] { 125, 250, 500, 1000 }, p.Polling, high ? new[] { "1 mm", "2 mm" } : null);
            Offer("snap", sensor[0], Extra.OffOn, v => Change(h => h[0] = (byte)v)); if (sensor[2] < 2) Offer("angle", sensor[2] == 0 ? 0 : (sbyte)sensor[1], Extra.Range(-30, 30), v => Change(h => { h[1] = (byte)v; h[2] = (byte)(v == 0 ? 0 : 1); }));
            if (dev.Product == 0x0AB8 || dev.Product == 0x0BB8) Offer("motion", sensor[4], Extra.OffOn, v => Change(h => h[4] = (byte)v)); return p; // the Haste 2 Wireless has the place for it but not the function
        }
        byte[] Sensor() { return Ask(0x36, 2, 0).Skip(2).Take(5).ToArray(); }
        void Change(Action<byte[]> change) { var h = (byte[])sensor.Clone(); change(h); Set(0x36, h); sensor = h; for (int i = 0; i < 4; i++) { Settle.For(30); if (Sensor().SequenceEqual(h)) return; } }
        /// <summary>Rate, enabled stages, stage in use, then value and colour of all five; the lift height sits with the angle settings and Motion Sync. Both are sent back as read but for the changed bytes.</summary>
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            bool high = Info.Lods != null && w.LOD != now.LOD, first = w.DPI != now.DPI || w.Polling != now.Polling; var t = (byte[])table.Clone(); var h = (byte[])sensor.Clone(); int at = 3 + t[2] * 5, v = w.DPI / 50 - 1;
            if (w.DPI != now.DPI) { t[at] = (byte)v; t[at + 1] = (byte)(v >> 8); } if (w.Polling != now.Polling) t[0] = (byte)(1 << Array.IndexOf(Rates, w.Polling)); if (first) Set(0x32, t); if (high) { h[3] = (byte)(w.LOD * 2); Set(0x36, h); } if (!first && !high) return;
            for (int i = 0; i < 4; i++) { Settle.For(30); var r = Values(); if (r.DPI == w.DPI && r.Polling == w.Polling && (!high || r.LOD == w.LOD)) return; }
        }
    }

    /// <summary>Simulated HyperX mice. Log holds what was sent; for the first Haste without the report number.</summary>
    public class SimHyperX : IFake
    {
        public int Pid = 0x0F8F, Stage = 1, Lod = 1, Rate = 8, Mask = 7, Cell = 82, Plug = 0; public bool On = true, Deaf, Junk, Gone, NoAck, Reject; public int[] Dpi = { 400, 800, 1600, 3200, 6400 }; public byte[] Sensor = { 1, 0xF6, 1, 0, 1 }; public byte[][] Colours = Enumerable.Range(0, 5).Select(i => new byte[] { (byte)(i + 1), (byte)(i + 11), (byte)(i + 21) }).ToArray(); public bool Saved; public List<string> Log = new List<string>();
        bool New { get { return Pid == 0x0AB8 || Pid == 0x0BB8 || Pid == 0x0D97 || Pid == 0x0F98; } }
        public Device Device { get { bool s = Pid == 0x0AB8 || Pid == 0x0BB8; return new Device { Path = "sim-hyperx", Name = "HyperX", Vendor = Pid == 0x1727 ? 0x0951 : 0x03F0, Product = Pid, Page = s ? 0xFF90 : 0xFF00, Usage = s ? 0xFF00 : 1, Input = New ? 64 : 65, Output = New ? 64 : 65 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimHyperX s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, s.New ? 0 : 1, s.New ? 32 : 8)); if (m.Length != (s.New ? 64 : 65)) return; var r = new byte[m.Length];
                if (!s.New)
                {
                    if (!s.On) return; q.Enqueue(new byte[65]); if (m[1] == 0x53) { r[1] = 0x53; r[5] = (byte)(s.Junk ? 9 : s.Stage); r[6] = 31; r[9] = 0xA0; for (int i = 0; i < 5; i++) { r[13 + i * 2] = (byte)(s.Dpi[i] / 100); r[14 + i * 2] = (byte)(s.Dpi[i] / 100 >> 8); } r[38] = (byte)s.Lod; q.Enqueue(r); }
                    else if (m[1] == 0x51) { r[1] = 0x51; r[5] = (byte)s.Cell; r[6] = (byte)s.Plug; q.Enqueue(r); }
                    else if (m[1] == 0xD3 && !s.Deaf) { if (m[2] == 2) s.Dpi[m[3]] = (m[5] | m[6] << 8) * 100; else if (m[2] == 5) s.Lod = m[5]; } else if (m[1] == 0xDE) s.Saved = m[2] == 3; return;
                }
                if (m[0] == 0x52 && s.Pid != 0x0AB8 && s.Pid != 0x0D97) { r[0] = 0x53; r[1] = 1; r[2] = (byte)(s.Gone ? 0 : 1); q.Enqueue(r); return; } if (!s.On || s.Gone) return; var e = new byte[64]; e[0] = 0xFB; q.Enqueue(e); r[0] = (byte)(m[0] + 1); r[1] = m[1];
                if (m[0] == 0x10) { r[35] = 0xF0; r[36] = 3; q.Enqueue(r); }
                else if (m[0] == 0x50 && m[1] == 2) { r[2] = (byte)s.Cell; r[3] = (byte)s.Plug; q.Enqueue(r); }
                else if (m[0] == 0x32 && m[1] == 2) { r[2] = (byte)(s.Junk ? 3 : s.Rate); r[3] = (byte)s.Mask; r[4] = (byte)s.Stage; for (int i = 0; i < 5; i++) { int v = s.Dpi[i] / 50 - 1; r[5 + i * 5] = (byte)v; r[6 + i * 5] = (byte)(v >> 8); s.Colours[i].CopyTo(r, 7 + i * 5); } q.Enqueue(r); }
                else if (m[0] == 0x36 && m[1] == 2) { s.Sensor.CopyTo(r, 2); q.Enqueue(r); }
                else if (m[1] == 1 && m[2] == 1 && m[3] == 0)
                {
                    if (!s.Deaf && !s.Reject) { if (m[0] == 0x36) s.Sensor = m.Skip(4).Take(5).ToArray(); else { s.Rate = m[4]; s.Mask = m[5]; s.Stage = m[6]; for (int i = 0; i < 5; i++) { s.Dpi[i] = ((m[7 + i * 5] | m[8 + i * 5] << 8) + 1) * 50; s.Colours[i] = m.Skip(9 + i * 5).Take(3).ToArray(); } } }
                    if (s.NoAck) return; r = new byte[64]; r[0] = 0xFF; r[1] = 1; for (int i = 2; i < 14; i++) r[i] = 0x5A; r[14] = m[0]; r[15] = 1; r[16] = (byte)(s.Reject ? 1 : 0); q.Enqueue(r);
                }
            }
        }
    }
}
