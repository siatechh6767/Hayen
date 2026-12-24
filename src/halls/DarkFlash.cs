using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>
    /// darkFlash EZ68 (also sold as AFGVK 68). Its values cannot be read, so only the actuation depth is offered: that command touches nothing else.
    /// Rapid trigger and SOCD share one unreadable mode per key, and lighting is replaced as a whole, so those stay on the maker's page.
    /// </summary>
    public static class DarkFlashHalls
    {
        // 2E3C:5745 looks like a chip maker's sample number that any product may carry, so the name the keyboard gives over USB has to match as well
        public static readonly Hall[] List = { new Hall { Url = "https://www.darkflash.com/", Owns = d => d.Vendor == 0x2E3C && d.Product == 0x5745 && d.Page == 0xFF00 && d.Input == 65 && d.Output == 65 && (Has(d, "EZ68") || Has(d, "AFGVK")), Layout = EzKeys.Layout, Board = EzKeys.Board } };
        internal static bool Has(Device d, string s) { return d.Name.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0; }
    }

    public class EzKeys : Magnet
    {
        const byte Lamp = 0x16, Depth = 0x9C, Order = 0x80; const int Keep = 2;
        // key number:HID usage, from the published drawing of the board
        const string Table = "0:41 1:30 2:31 3:32 4:33 5:34 6:35 7:36 8:37 9:38 10:39 11:45 12:46 13:42 76:76 16:43 17:20 18:26 19:8 20:21 21:23 22:28 23:24 24:12 25:18 26:19 27:47 28:48 29:49 75:75 32:57 33:4 34:22 35:7 36:9 37:10 38:11 39:13 40:14 41:15 42:51 43:52 44:40 57:78 48:225 49:29 50:27 51:6 52:25 53:5 54:17 55:16 58:54 59:55 60:56 61:229 56:82 62:77 64:224 65:227 66:226 68:44 70:230 72:228 77:80 78:81 79:79";
        static byte[] Trade(IPipe p, Device d, byte cmd, params byte[] v)
        {
            if (v.Length > 60 || !(cmd == Lamp && v.Length == 1 && v[0] == 0 || cmd == Depth || cmd == Order && v.Length == 1 && v[0] == Keep)) throw new Exception("Command not allowed");
            var q = new byte[d.Output]; q[1] = 0xAA; q[2] = (byte)v.Length; q[3] = cmd; int sum = 0xAA + 1 + v.Length + 2 + cmd + 3; for (int i = 0; i < v.Length; i++) { q[5 + i] = v[i]; sum += v[i] + i + 4; } q[4] = (byte)sum;
            p.Write(q); return Hall.Wait(p, d.Input, 1000, r => r[1] == 0xAA && r[3] == cmd);
        }
        /// <summary>The lighting record is the only thing the keyboard is known to report. Its shape shows that this really is the documented protocol.</summary>
        static void Check(IPipe p, Device d) { var r = Trade(p, d, Lamp, 0); if (r[2] < 38 || r[2] > 60) throw Hall.Odd(); }

        public static Definition Layout(IBus bus, Device d)
        {
            using (var p = bus.Open(d, true)) Check(p, d); var use = Table.Split(' ').Select(x => x.Split(':')).ToDictionary(x => int.Parse(x[0]), x => int.Parse(x[1])); use[71] = Codes.Fn;
            return Definition.Standard(DarkFlashHalls.Has(d, "EZ68") ? "darkFlash EZ68" : "AFGVK 68", d, 80, use);
        }
        int[] ids;
        public static Board Board(IBus bus, Device d, Definition f)
        {
            var m = new EzKeys { Step = 10, MinAct = 10, MaxAct = 2000, HasRapid = false, MaxPairs = 0, Reads = false, ReadsPairs = false, ids = f.Keys.Select(Magnet.Id).ToArray() }; return new Board { Mag = m, State = m.Read(bus, d) };
        }
        /// <summary>Not the keyboard's values, which nobody can read, but a starting point for the page.</summary>
        public override MagState Read(IBus bus, Device d) { return new MagState { Ids = ids, Tunes = ids.Select(x => new Tune { Act = 1500, Rel = 1500 }).ToArray() }; }
        void Send(IPipe p, Device d, MagState s, int[] at)
        {
            for (int n = 0; n < at.Length; n += 28) { Trade(p, d, Depth, at.Skip(n).Take(28).SelectMany(i => new[] { (byte)ids[i], (byte)(s.Tunes[i].Act / 10) }).ToArray()); Settle.For(10); }
            Settle.For(50); Trade(p, d, Order, Keep);
        }
        /// <summary>now is null when nothing is known yet: then every key is sent.</summary>
        public override void Write(IBus bus, Device d, MagState want, MagState now)
        {
            var at = Enumerable.Range(0, ids.Length).Where(i => now == null || want.Tunes[i].Act != now.Tunes[i].Act).ToArray(); if (at.Length == 0) return;
            if (at.Any(i => want.Tunes[i].Act < MinAct || want.Tunes[i].Act > MaxAct)) throw new Exception("Invalid value");
            using (var p = bus.Open(d, true)) { Check(p, d); try { Send(p, d, want, at); } catch { if (now != null) try { Send(p, d, now, at); } catch { } throw; } }
        }
    }

    /// <summary>Simulated EZ68: Depth and Saved hold the actuation of 80 key places in 0.01 mm.</summary>
    public class SimEzKeys : IFake
    {
        public string Name = "OHID 6812-EZ68"; public List<string> Log = new List<string>(); public byte[] Depth = Enumerable.Repeat((byte)120, 80).ToArray(), Saved; public int Bad, FailAt = -1, Size = 40; public bool Mute; int count;
        public SimEzKeys() { Saved = (byte[])Depth.Clone(); }
        public Device Device { get { return new Device { Path = "sim-ez68", Name = Name, Vendor = 0x2E3C, Product = 0x5745, Page = 0xFF00, Usage = 1, Input = 65, Output = 65 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimEzKeys s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool SetFeature(byte[] b) { return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public void Write(byte[] m)
            {
                if (m.Length != 65 || m[0] != 0 || m[1] != 0xAA || m[2] > 60) { s.Bad++; return; } int n = m[2], sum = 176 + n + m[3]; for (int i = 0; i < n; i++) sum += m[5 + i] + 4 + i; if ((sum & 255) != m[4]) { s.Bad++; return; }
                s.Log.Add(BitConverter.ToString(m, 1, 4 + n)); if (s.Mute || m[3] == 0x9C && s.count++ == s.FailAt) return; var r = new byte[65]; r[1] = 0xAA; r[3] = m[3];
                if (m[3] == 0x16) r[2] = (byte)s.Size; else if (m[3] == 0x9C && n % 2 == 0) { for (int i = 0; i < n; i += 2) if (m[5 + i] < 80) s.Depth[m[5 + i]] = m[6 + i]; else s.Bad++; } else if (m[3] == 0x80 && n == 1 && m[5] == 2) s.Saved = (byte[])s.Depth.Clone(); else { s.Bad++; return; }
                q.Enqueue(new byte[65]); q.Enqueue(r);
            }
        }
    }
}
