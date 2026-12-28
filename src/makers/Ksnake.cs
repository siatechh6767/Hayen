using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>K-snake X11 and two mice built on it, Noir M2-NEX and AJAZZ AJ139 V2 MC. One 64-byte message reads all settings, another writes them all. Only the USB name tells the three apart.</summary>
    public static class KsnakeMakers
    {
        public static readonly Maker[] List = { new Maker { Owns = d => (d.Vendor == 0xA8A4 || d.Vendor == 0xA8A5) && d.Product == 0x2255 && d.Page == 0xFF01 && d.Usage == 0x10 && d.Input == 65 && d.Output == 65, Air = d => d.Vendor == 0xA8A5, Open = (b, d) => new KsnakeMouse(b, d) } };
    }

    public class KsnakeMouse : MakerMouse
    {
        public static int Pace = 1; // tests set 0
        public KsnakeMouse(IBus bus, Device d) : base(bus, d, true) { }
        string Usb { get { return new string(dev.Name.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()); } }
        protected override string Name { get { return Usb == "m2nex" ? "Noir M2-NEX" : Usb == "aj139v2mc" || Usb == "ajazzaj139v2mc" ? "AJAZZ AJ139 V2 MC" : "K-snake X11"; } } protected override string Url { get { return Name[0] == 'A' ? "https://www.a-jazz.com/" : "https://x1a11.yjx2012.com/"; } }
        byte[] all;
        static bool Good(byte[] r) { int n = r[12]; return r[11] >= 1 && r[11] <= 4 && n >= 1 && n <= 6 && r[13] >= 1 && r[13] <= n && Enumerable.Range(0, n).All(i => { int v = r[14 + 2 * i] | r[15 + 2 * i] << 8; return v >= 50 && v <= 26000; }); }
        /// <summary>The first question to a sleeping mouse is often lost, so it is asked again. Replies do not name the question; one that cannot be the settings is skipped.</summary>
        void Load()
        {
            var q = new byte[65]; new byte[] { 0x55, 0x0E, 0xA5, 0x0B, 0x2F, 1, 1 }.CopyTo(q, 1); bool heard = false;
            for (int i = 0; i < 3; i++) { pipe.Write(q); try { all = Wait(500, r => { heard = true; return Good(r); }); return; } catch (Exception) { } }
            if (heard) throw new Refused(); throw new Exception("마우스 응답 없음");
        }
        protected override MouseProfile Values()
        {
            Load(); int at = 12 + 2 * all[13]; X = Y = all[at] | all[at + 1] << 8; if (X < 200 || X > 12000) throw new Refused(); var p = new MouseProfile { DPI = X, Polling = 125 << (all[11] - 1) }; bool h = all[50] == 1 || all[50] == 2; if (h) p.LOD = all[50] - 1;
            Describe("ksnake-" + dev.Vendor.ToString("x4") + "-" + Usb, dev.Vendor == 0xA8A5 && Usb.Contains("x11"), Steps(200, 12000, 100), new[] { 125, 250, 500, 1000 }, p.Polling, h ? new[] { "Low", "High" } : null); // confirmed on the X11 through its receiver
            Offer("sleep", all[53] * 60, Extra.Minutes(1, 3, 5, 10, 20, 30, 60), v => { all[53] = (byte)(v / 60); Store(); }); return p;
        }
        Power Cell()
        {
            var q = new byte[65]; new byte[] { 0x55, 0x30, 0xA5, 0x0B, 0x2E, 1, 1 }.CopyTo(q, 1); pipe.Write(q); var r = Wait(250, x => !Good(x)); return Power.Of(r[9], r[10] < 2 ? r[10] == 1 : (bool?)null); // late settings replies are skipped
        }
        /// <summary>Nothing marks a reply as the battery, and the receiver also sends notices of its own, so two replies have to agree.</summary>
        public override Power Battery() { var p = Cell(); return p != null && p.Same(Cell()) ? p : null; }
        /// <summary>Everything goes back as it was read. The byte for waking and moving light sits one place earlier than in the reply.</summary>
        void Store()
        {
            var q = new byte[65]; new byte[] { 0x55, 0x0F, 0xAE, 0x0A, 0x2F, 1, 1 }.CopyTo(q, 1); Array.Copy(all, 10, q, 10, 16); Array.Copy(all, 49, q, 49, 6); q[55] = all[56];
            pipe.Write(q); try { Wait(800, r => true); } catch (Exception) { } Thread.Sleep(250 * Pace); // the receipt is not needed: the settings are read back next
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            var old = (byte[])all.Clone(); if (w.DPI != now.DPI) { int at = 12 + 2 * all[13]; all[at] = (byte)w.DPI; all[at + 1] = (byte)(w.DPI >> 8); } if (w.Polling != now.Polling) all[11] = (byte)(1 + Array.IndexOf(new[] { 125, 250, 500, 1000 }, w.Polling)); if (Info.Lods != null && w.LOD != now.LOD) all[50] = (byte)(w.LOD + 1);
            if (!all.SequenceEqual(old)) Store();
        }
    }

    /// <summary>Simulated X11. Set is the settings as the reply carries them, from its tenth byte.</summary>
    public class SimKsnake : IFake
    {
        public int Vid = 0xA8A5, Lost = 1, Cell = 67, Plug = 1, Notices; public string Usb = "K-snake X11"; public bool On = true, Deaf; public List<string> Log = new List<string>(); public byte[] Reply = new byte[65];
        public SimKsnake() { Reply[1] = 0xAA; Reply[10] = 2; Reply[11] = 4; Reply[12] = 6; Reply[13] = 3; var v = new[] { 800, 1200, 1600, 3200, 5000, 12000 }; for (int i = 0; i < 6; i++) { Reply[14 + 2 * i] = (byte)v[i]; Reply[15 + 2 * i] = (byte)(v[i] >> 8); } new byte[] { 0, 1, 53, 2, 10, 0, 0x99, 0x12 }.CopyTo(Reply, 49); }
        public Device Device { get { return new Device { Path = "sim-ksnake", Name = Usb, Vendor = Vid, Product = 0x2255, Page = 0xFF01, Usage = 0x10, Input = 65, Output = 65 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimKsnake s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 24)); if (!s.On || m.Length != 65 || m[0] != 0 || m[1] != 0x55 || s.Lost-- > 0) return;
                if (m[2] == 0x0E && m[3] == 0xA5 && m[4] == 0x0B && m[5] == 0x2F && m[6] == 1 && m[7] == 1) q.Enqueue((byte[])s.Reply.Clone());
                else if (m[2] == 0x30 && m[3] == 0xA5 && m[4] == 0x0B && m[5] == 0x2E && m[6] == 1 && m[7] == 1) { var r = new byte[65]; if (s.Notices-- > 0) { r[9] = 3; q.Enqueue(r); return; } q.Enqueue((byte[])s.Reply.Clone()); r[1] = 0xAA; r[9] = (byte)s.Cell; r[10] = (byte)s.Plug; q.Enqueue(r); }
                else if (m[2] == 0x0F && m[3] == 0xAE && m[4] == 0x0A && m[5] == 0x2F && m[6] == 1 && m[7] == 1) { if (!s.Deaf) { Array.Copy(m, 10, s.Reply, 10, 16); Array.Copy(m, 49, s.Reply, 49, 6); s.Reply[56] = m[55]; } var r = new byte[65]; r[1] = 0xAA; q.Enqueue(r); }
            }
        }
    }
}
