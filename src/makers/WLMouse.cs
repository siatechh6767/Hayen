using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Hayen
{
    public static class WLMouseModels
    {
        public class Model { public string Name; public bool Air, V2; }
        /// <summary>Usually the receiver has an even number and the cable the next one.</summary>
        static readonly Dictionary<int, Model> all = Load();
        static Dictionary<int, Model> Load()
        {
            var t = new Dictionary<int, Model>(); Action<int, string> pair = (id, name) => { t[id] = new Model { Name = "WLmouse " + name, Air = true, V2 = id == 0xA856 }; t[id + 1] = new Model { Name = "WLmouse " + name, V2 = id == 0xA856 }; };
            pair(0xA856, "Beast X V2"); pair(0xA860, "Beast G"); pair(0xA863, "Huan"); pair(0xA866, "Beast Miao"); pair(0xA868, "Beast Mini Pro"); pair(0xA870, "Beast X Pro"); pair(0xA872, "Strider"); pair(0xA874, "Ying"); pair(0xA878, "Sword X"); pair(0xA880, "Beast Max"); pair(0xA883, "Beast X"); pair(0xA885, "Beast Mini"); return t;
        }
        public const int Hub = 0xA882; // the 1K receiver, the same for every model
        public static int Count { get { return all.Count; } }
        public static Model Find(int id) { Model m; return all.TryGetValue(id, out m) ? m : id == Hub ? new Model { Name = "WLmouse 1K receiver", Air = true } : null; }
    }

    /// <summary>WLmouse. All but the Beast X 4K take 64-byte feature reports with a page and a command; the 4K keeps its settings in a block that is read and written in pieces.</summary>
    public static class WLMouseMakers
    {
        public const string Url = "https://gm.wlmouse.gg/";
        // The usage page is not documented, so the known product and the report sizes decide. The 512-byte interface for the receiver's screen is left out by its size.
        public static readonly Maker[] List =
        {
            new Maker { Owns = d => d.Vendor == 0x36A7 && d.Feature == 65 && WLMouseModels.Find(d.Product) != null, Air = d => WLMouseModels.Find(d.Product).Air, Shared = d => d.Page == 1 && (d.Usage == 2 || d.Usage == 6), Open = (b, d) => new WLMouseSession(b, d) },
            new Maker { Owns = d => d.Vendor == 0x36A7 && d.Product == 0xA887 && d.Input == 64 && d.Output == 64 && !(d.Page == 1 && (d.Usage == 2 || d.Usage == 6)), Air = d => true, Open = (b, d) => new WLMouse4K(b, d) },
        };
    }

    public class WLMouseSession : MakerMouse
    {
        WLMouseModels.Model model; int paired, tries = 9; byte profile, mode; int stage; byte[] table;
        public WLMouseSession(IBus bus, Device d) : base(bus, d, false) { model = WLMouseModels.Find(d.Product); }
        protected override string Name { get { return model.Name; } } protected override string Url { get { return WLMouseMakers.Url; } }
        /// <summary>
        /// q[1..2] zero, then target (1 pairing, 2 mouse), length, page, command and data. The reply has a status in place of q[1] and repeats page and command: A1 or 02 done, A2 not known to this mouse.
        /// Returns what follows the command. Page 0 also holds reset and profile commands, so writing is limited to page 1.
        /// </summary>
        byte[] Ask(int target, int page, int command, int length, params byte[] data)
        {
            if (command < 0x80 && !(page == 1 && new[] { 0, 1, 4, 8, 9, 10 }.Contains(command))) throw new Exception("Command not allowed");
            var q = new byte[65]; q[3] = (byte)target; q[4] = (byte)length; q[5] = (byte)page; q[6] = (byte)command; data.CopyTo(q, 7);
            for (int i = 0; i < tries; i++)
            {
                if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); Settle.For(i < 4 ? 30 : 150); var r = new byte[65]; if (!pipe.GetFeature(r) || r[5] != page || r[6] != command) continue;
                if (r[1] == 0xA2) throw new Refused(); if (r[1] == 0xA1 || r[1] == 2) return r.Skip(7).ToArray();
            }
            throw new Exception("마우스 응답 없음");
        }
        byte[] Get(int command, int length = 2) { return Ask(2, 1, command, length, profile); }
        void Set(int command, params byte[] v) { Ask(2, 1, command, v.Length + 1, new[] { profile }.Concat(v).ToArray()); }
        /// <summary>-1 when this mouse does not have the switch.</summary>
        int Flag(int command) { try { int v = Get(command)[1]; return v < 2 ? v : -1; } catch (Refused) { return -1; } }
        static readonly byte[] Codes = { 8, 4, 2, 1, 0x20, 0x40, 0x80 }, Heights = { 0x87, 1, 2 }; static readonly int[] Hz = { 125, 250, 500, 1000, 2000, 4000, 8000 };
        /// <summary>The receiver says which mouse it is paired with. The shared one is of no use without that answer.</summary>
        void Meet()
        {
            if (paired != 0 || !WLMouseModels.Find(dev.Product).Air) return; WLMouseModels.Model m = null; int id = 0; try { var a = Ask(1, 0, 0x8B, 6, 2); id = a[4] << 8 | a[5]; m = id == WLMouseModels.Hub ? null : WLMouseModels.Find(id); } catch (Refused) { }
            if (m != null) { model = m; paired = id; } else if (dev.Product == WLMouseModels.Hub) throw new Refused();
        }
        protected override MouseProfile Values()
        {
            Meet(); var p = new MouseProfile(); int max = model.V2 ? 50000 : 30000; try { profile = Ask(2, 0, 0x85, 1)[0]; } catch (Refused) { profile = 1; } if (profile == 0) profile = 1; if (profile > 8) throw new Refused();
            table = Ask(2, 1, 0x81, 10, profile, 6); int n = table[1]; stage = Get(0x82)[1]; if (n < 1 || n > 6 || stage < 1 || stage > n) throw new Refused(); Func<int, int> word = at => table[at] << 8 | table[at + 1];
            int split = Flag(0x8D); for (int i = 0; i < n; i++) { int x = word(2 + i * 4), y = split == 0 ? x : word(4 + i * 4); if (x < 50 || x > max || y < 50 || y > max) throw new Refused(); if (i == stage - 1) { X = x; Y = y; } } p.DPI = X; // with split axes off the mouse does not use Y
            int z = Get(0x80)[1], hz = z == 0x10 ? 3 : Array.IndexOf(Codes, (byte)z); if (hz < 0) throw new Refused(); p.Polling = Hz[hz]; var k = Regex.Match(dev.Name, @"(\d+)\s*K\b", RegexOptions.IgnoreCase); int top = dev.Product == WLMouseModels.Hub ? 1000 : k.Success && k.Length < 6 ? int.Parse(k.Groups[1].Value) * 1000 : 8000; // the name of the receiver tells its limit
            var l = Get(0x88, 3); mode = l[2]; int h = Array.IndexOf(Heights, l[1]); if (model.V2 && mode != 3 && mode != 11) h = -1; if (h >= 0) p.LOD = h; int a1 = Flag(0x89), b = Flag(0x8A), c = Flag(0x84); p.Motion = a1 == 1; p.Hyper = b == 1; p.Snap = c == 1;
            Describe("wlmouse-" + dev.Product.ToString("x4") + (paired == 0 ? "" : "-" + paired.ToString("x4")), false, Steps(50, max, 50), Hz.Where(v => v <= top).ToArray(), p.Polling, h < 0 ? null : new[] { "0.7 mm", "1 mm", "2 mm" }, a1 < 0 || b < 0 ? null : c < 0 ? new[] { "Motion Sync", "Ripple" } : Three); return p;
        }
        /// <summary>Two bytes: 1 while charging, then the percentage. Six tries take about 0.4 s, so a mouse that just fell asleep holds nothing up.</summary>
        public override Power Battery()
        {
            tries = 6; try { var r = Ask(2, 0, 0x83, 2); return Power.Of(r[1], r[0] < 2 ? r[0] == 1 : (bool?)null); } finally { tries = 9; }
        }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI) { var t = table.Skip(1).Take(1 + table[1] * 4).ToArray(); int at = stage * 4 - 3; t[at] = t[at + 2] = (byte)(w.DPI >> 8); t[at + 1] = t[at + 3] = (byte)w.DPI; Set(1, t); }
            if (w.Polling != now.Polling) { Set(0, Codes[Array.IndexOf(Hz, w.Polling)]); Settle.For(200); } if (Info.Lods != null && w.LOD != now.LOD) { if (model.V2) Set(8, Heights[w.LOD], mode); else Set(8, Heights[w.LOD]); } if (Info.Toggles.Length == 0) return; // the V2 also stores how exactly it measures
            if (w.Motion != now.Motion) Set(9, (byte)(w.Motion ? 1 : 0)); if (w.Hyper != now.Hyper) Set(10, (byte)(w.Hyper ? 1 : 0)); if (Info.Toggles.Length == 3 && w.Snap != now.Snap) Set(4, (byte)(w.Snap ? 1 : 0));
        }
    }

    public class WLMouse4K : MakerMouse
    {
        const int Size = 0x75; int start; byte[] block;
        public WLMouse4K(IBus bus, Device d) : base(bus, d, true) { }
        protected override string Name { get { return "WLmouse Beast X 4K"; } } protected override string Url { get { return WLMouseMakers.Url; } }
        public static int Crc(byte[] b, int from, int count) { int c = 0xFFFF; for (int i = from; i < from + count; i++) { c ^= b[i]; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? c >> 1 ^ 0xA001 : c >> 1; } return c; }
        /// <summary>Report 4: CRC (Modbus) of the 29 bytes after it, command, length, address, status, up to 24 bytes. 1 opens and 2 closes a change, 5 reads, 6 writes.</summary>
        byte[] Ask(byte command, int at, int length, byte[] data = null)
        {
            if (command != 1 && command != 2 && command != 5 && !(command == 6 && data != null && length <= 24 && at >= start && at + length <= start + Size)) throw new Exception("Command not allowed");
            var q = new byte[64]; q[0] = 4; q[3] = command; q[4] = (byte)length; q[5] = (byte)at; q[6] = (byte)(at >> 8); if (data != null) data.CopyTo(q, 8); int c = Crc(q, 3, 29); q[1] = (byte)c; q[2] = (byte)(c >> 8); pipe.Write(q);
            var r = Wait(1000, x => x[0] == 4 && x[3] == command && x[5] == q[5] && x[6] == q[6]); if (r[7] >= 0xFE) throw new Refused(); if (command == 5 && r[4] < length) throw new Refused(); return r.Skip(8).Take(length).ToArray(); // whether replies carry the same CRC is not documented
        }
        static readonly int[] Hz = { 125, 250, 500, 1000, 2000, 4000 };
        /// <summary>From the start of the profile: 09 stages in use, 0A high speed mode, 0B rate, 0C stage, 0D lift-off, 0E eight stages of 9 bytes (on, split axes, X, Y, colour).</summary>
        protected override MouseProfile Values()
        {
            int n = Ask(5, 0, 1)[0]; if (n > 7) throw new Refused(); start = n << 7; var b = new byte[Size]; for (int at = 0; at < Size; at += 24) Ask(5, start + at, Math.Min(24, Size - at)).CopyTo(b, at); block = b;
            var p = new MouseProfile(); if (b[9] < 1 || b[9] > 8 || b[12] >= b[9] || b[11] >= Hz.Length) throw new Refused(); int s = Slot; X = b[s + 2] | b[s + 3] << 8; Y = b[s + 1] == 0 ? X : b[s + 4] | b[s + 5] << 8; if (X < 50 || X > 26000 || Y < 50 || Y > 26000) throw new Refused();
            p.DPI = X; p.Polling = Hz[b[11]]; bool high = b[13] < 2; if (high) p.LOD = b[13]; Describe("wlmouse-a887", false, Steps(50, 26000, 50), Hz, p.Polling, high ? new[] { "1 mm", "2 mm" } : null); return p;
        }
        int Slot { get { return 14 + block[12] * 9; } }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            var b = (byte[])block.Clone(); if (w.DPI != now.DPI) { int s = Slot; b[s + 2] = (byte)w.DPI; b[s + 3] = (byte)(w.DPI >> 8); if (b[s + 1] != 0) { b[s + 4] = b[s + 2]; b[s + 5] = b[s + 3]; } }
            if (w.Polling != now.Polling) { b[11] = (byte)Array.IndexOf(Hz, w.Polling); if (w.Polling > 1000) b[10] = 0; } if (Info.Lods != null) b[13] = (byte)w.LOD; // high speed mode does not exist above 1000 Hz
            Ask(1, 0, 0); try { for (int at = 0; at < Size; at += 24) { var part = b.Skip(at).Take(24).ToArray(); if (!part.SequenceEqual(block.Skip(at).Take(24))) Ask(6, start + at, part.Length, part); } } finally { try { Ask(2, 0, 0); } catch { } } // reading back shows whether it was kept
        }
    }

    /// <summary>A simulated mouse with pages and commands. Table is what it stores: profile, number of stages, then X and Y of each stage, high byte first.</summary>
    public class SimWLMouse : IFake
    {
        public int Pid = 0xA883, Paired = 0xA883, Rate = 1, Lod = 1, Mode = 3, Stage = 2, Cell = 82, Plug; public string Label = "WLmouse 8K receiver"; public bool On = true, Deaf, NoSnap; public bool[] Flags = { true, false, false, false }; public List<string> Log = new List<string>();
        public byte[] Table = { 1, 3, 1, 0x90, 1, 0x90, 3, 0x20, 3, 0x20, 6, 0x40, 6, 0x40, 0x0C, 0x80, 0x0C, 0x80, 0x19, 0, 0x19, 0, 0x75, 0x30, 0x75, 0x30 };
        public Device Device { get { return new Device { Path = "sim-wl", Name = Label, Vendor = 0x36A7, Product = Pid, Page = 0xFFFF, Usage = 0, Feature = 65 }; } } public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimWLMouse s; byte[] last = new byte[65]; public void Dispose() { } public void Write(byte[] m) { throw new Exception("no"); } public byte[] Read(int n) { throw new Exception("no"); } public byte[] Read(int n, int ms) { throw new Exception("no"); } public bool GetFeature(byte[] b) { if (s.On) last.CopyTo(b, 0); return s.On; }
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 14)); if (!s.On) return true; if (s.Log.Count % 5 == 4) return true; var r = (byte[])m.Clone(); r[1] = (byte)(s.Log.Count % 2 == 0 ? 0xA1 : 2); last = r; int t = m[3], g = m[5], c = m[6], v = m[8]; if (m.Length != 65 || m[0] != 0) { r[1] = 0xA2; return true; } // every fifth request gets no new answer
                if (t == 1 && g == 0 && c == 0x8B && m[7] == 2) { if (s.Paired == 0) r[1] = 0xA2; r[11] = (byte)(s.Paired >> 8); r[12] = (byte)s.Paired; return true; } if (t != 2) { r[1] = 0xA2; return true; }
                if (g == 0 && c == 0x85) { r[7] = s.Table[0]; return true; } if (g == 0 && c == 0x83 && s.Cell >= 0) { r[7] = (byte)s.Plug; r[8] = (byte)s.Cell; return true; } if (g != 1 || m[7] != s.Table[0]) { r[1] = 0xA2; return true; } int f = new[] { 9, 10, 4, 13 }.ToList().IndexOf(c & 0x7F);
                if (c == 0x81) s.Table.CopyTo(r, 7); else if (c == 1) { if (!s.Deaf) Array.Copy(m, 7, s.Table, 0, m[4]); } else if (c == 0x82) r[8] = (byte)s.Stage; else if (c == 0x80) r[8] = (byte)s.Rate; else if (c == 0) s.Rate = v; else if (c == 0x88) { r[8] = (byte)s.Lod; r[9] = (byte)s.Mode; } else if (c == 8) { s.Lod = v; if (m[4] == 3) s.Mode = m[9]; }
                else if (f < 0 || f == 2 && s.NoSnap) r[1] = 0xA2; else if (c >= 0x80) r[8] = (byte)(s.Flags[f] ? 1 : 0); else s.Flags[f] = v == 1; return true;
            }
        }
    }

    /// <summary>A simulated Beast X 4K. Mem is its settings memory, eight profiles of 128 bytes.</summary>
    public class SimWLMouse4K : IFake
    {
        public byte[] Mem = Fresh(); public bool On = true, Deaf, Open1; public List<string> Log = new List<string>();
        static byte[] Fresh() { var m = new byte[1024]; for (int i = 0; i < 1024; i++) m[i] = (byte)(i * 7); m[0] = 1; int s = 128; m[s + 9] = 4; m[s + 10] = 1; m[s + 11] = 3; m[s + 12] = 1; m[s + 13] = 0; for (int i = 0; i < 8; i++) { int a = s + 14 + i * 9, v = 400 << i; m[a] = 1; m[a + 1] = 0; m[a + 2] = (byte)v; m[a + 3] = (byte)(v >> 8); } return m; }
        public Device Device { get { return new Device { Path = "sim-wl4", Name = "Beast X 4K", Vendor = 0x36A7, Product = 0xA887, Page = 0xFF00, Usage = 1, Input = 64, Output = 64 }; } } public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimWLMouse4K s; readonly Queue<byte[]> q = new Queue<byte[]>(); public void Dispose() { } public bool GetFeature(byte[] b) { return false; } public bool SetFeature(byte[] b) { return false; } public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { if (q.Count == 0) throw new Exception("HID timeout"); return q.Dequeue(); }
            public void Write(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 10)); int c = 0xFFFF; for (int i = 3; i < 32; i++) { c ^= m[i]; for (int k = 0; k < 8; k++) c = c % 2 == 1 ? c / 2 ^ 0xA001 : c / 2; } if (!s.On || m.Length != 64 || m[0] != 4 || (m[1] | m[2] << 8) != c) return;
                q.Enqueue(new byte[64]); var r = new byte[64]; Array.Copy(m, r, 7); int at = m[5] | m[6] << 8; if (m[3] == 1) s.Open1 = true; else if (m[3] == 2) s.Open1 = false; else if (m[3] == 5) Array.Copy(s.Mem, at, r, 8, m[4]); else if (m[3] == 6 && s.Open1) { if (!s.Deaf) Array.Copy(m, 8, s.Mem, at, m[4]); } else r[7] = 0xFF; q.Enqueue(r);
            }
        }
    }
}
