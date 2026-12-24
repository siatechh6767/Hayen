using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Hayen
{
    /// <summary>
    /// LAMZU's newer mice and the sister brands built on the same platform: one 64-byte feature report each way, addressed by page and command.
    /// The Atlantis generation (vendor 3554) works differently and is handled in Atk.cs.
    /// </summary>
    public static class LamzuModels
    {
        public class Model { public int Vendor, Product, Max, Stages = 6, Target = 2; public string Name, Url; public bool Air, Luna, Hub, NoLow; public int[] Rates; }
        static readonly int[] K1 = { 125, 250, 500, 1000 }, K8 = { 500, 1000, 2000, 4000, 8000 }, All = { 125, 250, 500, 1000, 2000, 4000, 8000 }, Two = { 500, 1000 };
        public static readonly List<Model> Models = Load();
        static List<Model> Load()
        {
            var l = new List<Model>();
            Func<int, int, string, string, bool, int[], int, Model> add = (v, p, name, url, air, rates, max) => { var m = new Model { Vendor = v, Product = p, Name = name, Url = url, Air = air, Rates = rates, Max = max }; l.Add(m); return m; };
            const int S = 0x373E, L = 0x37B0; const string Lz = "https://www.lamzu.net/", Sh = "https://attackshark.com/", Lu = "https://mouse.lunafury.games/", Ar = "https://webapp.arbiterstudio.com/", Un = "https://xvalleyinno.top/BlackLotus/";
            // vendor 373E is shared by several brands
            add(S, 0x16, "LAMZU Maya X V2", Lz, true, K8, 30000); add(S, 0x1C, "LAMZU Maya X", Lz, false, K1, 30000); add(S, 0x1D, "LAMZU Maya X", Lz, true, K1, 30000); add(S, 0x1E, "LAMZU Maya X", Lz, true, K8, 30000);
            add(S, 0x98, "RAWM Leviathan V4 GT", null, false, All, 45000); add(S, 0x99, "RAWM Leviathan V4 GT", null, true, All, 45000); add(S, 0x6A, "CRDRAKO KO-ONE", null, false, All, 30000).Target = 0; add(S, 0x6B, "CRDRAKO KO-ONE", null, true, All, 30000);
            foreach (var x in new[] { new { P = 0x21, N = "R6" }, new { P = 0x3A, N = "R8" }, new { P = 0x46, N = "R5 Ultra" } }) { add(S, x.P, "Attack Shark " + x.N, Sh, false, K1, 42000); add(S, x.P + 1, "Attack Shark " + x.N, Sh, true, All, 42000); }
            Action<Model, int, int> luna = (m, stages, target) => { m.Luna = true; m.Stages = stages; m.Target = target; };
            luna(add(S, 0x32, "LunaFury LUNA33", Lu, false, K1, 30000), 6, 0); luna(add(S, 0x33, "LunaFury LUNA33", Lu, true, All, 30000), 6, 2); luna(add(S, 0x54, "LunaFury TYPE33", Lu, false, All, 30000), 5, 0); luna(add(S, 0x84, "LunaFury TYPE33", Lu, true, All, 30000), 5, 2);
            add(S, 0x66, "Vancer Akitsu Medium 3950", Ar, false, Two, 30000).Stages = 5; add(S, 0x67, "Vancer Akitsu Medium 3950", Ar, true, K8, 30000).Stages = 5; add(S, 0x3C, "Unius Black Lotus", Un, false, Two, 26000).Stages = 5; add(S, 0x3D, "Unius Black Lotus", Un, true, K8, 26000).Stages = 5;
            foreach (var m in new[] { add(S, 9, "Vancer Akitsu 3395", Ar, false, Two, 26000), add(S, 10, "Vancer Akitsu 3395", Ar, true, K8, 26000) }) { m.Stages = 5; m.NoLow = true; }
            // LAMZU's own vendor number. The first two are receivers shared by every model; the mouse behind them is asked for.
            add(L, 1, "LAMZU Aurora 8K Receiver", Lz, true, K8, 30000).Hub = true; add(L, 3, "LAMZU Aurora 1K Receiver", Lz, true, K1, 30000).Hub = true;
            // product:name, then c cable or r receiver, 1 or 8 for its rates, * for 50000 DPI
            const string own = "05:Tachi:c1|0b:Tachi:r1|0c:Tachi:r8|07:Paro Aurora:c1|0d:Paro Aurora:r1|0e:Paro Aurora:r8|09:Inca 8K:c1|0f:Inca 8K:r1|10:Inca 8K:r8|11:Maya:c1|13:Maya:r1|15:Maya:r8|17:Thorn:c1|19:Thorn:r1|1b:Thorn:r8|1c:Tachi Lite:c1|1e:Tachi Lite:r8|1f:Maya X V2:c1|21:Thorn V2:c1|23:Thorn V2:r8|25:Atlantis OG Champion:c1|27:Atlantis OG Champion:r8|28:Atlantis Mini:c1|2a:Atlantis Mini:r8|2b:Atlantis Mini:r1|2c:Maya M (54H20):c8|2e:Maya M / Thorn V2 8K Receiver:r8*|30:Thorn V2 (54H20):c8*|32:Thorn V2 (54H20):r8*|34:DM198 (54H20):c8|36:Aurora 54H20 8K Receiver:r8*|38:DM198_OP (54H20):c8|3a:Maya X (54H20):c8|3b:Maya X (54H20):r8|3c:Maya (54H20):c8|3e:Atlantis Mini (54H20):c8|3f:Atlantis Mini (54H20):r8|40:Thorn V2 (54H20 3955):c8*|42:Orcus:c8*|44:Maya X (LM20):c8*|46:Mini (LM20):c8*|48:Aurora LM20 8K Receiver:r8*|50:Maya (LM20):c8*|52:Maya M (LM20):c8*|54:Mini (LM20):r8*|56:Orcus V2 (LM20):c8*|58:LX11 (LM20):c8*|5a:Inca V2 (LM20):c8*";
            foreach (var x in own.Split('|')) { var p = x.Split(':'); add(L, Convert.ToInt32(p[0], 16), "LAMZU " + p[1], Lz, p[2][0] == 'r', p[2][1] == '8' ? K8 : K1, p[2].EndsWith("*") ? 50000 : 30000); }
            l.First(m => m.Vendor == L && m.Product == 0x3F).Rates = new[] { 125, 500, 1000, 2000, 4000, 8000 }; return l;
        }
        public static Model Find(int vendor, int product) { return Models.FirstOrDefault(m => m.Vendor == vendor && m.Product == product); }
    }
    public static class LamzuMakers
    {
        // The Inca's settings are on page FFFF. For vendor 373E the page is not documented for every brand, so there the known product and the 64-byte feature report decide.
        public static readonly Maker[] List = { new Maker { Owns = d => (d.Vendor == 0x373E || d.Vendor == 0x37B0 && d.Page == 0xFFFF) && d.Feature == 65 && LamzuModels.Find(d.Vendor, d.Product) != null, Air = d => LamzuModels.Find(d.Vendor, d.Product).Air, Shared = d => d.Page == 1 && (d.Usage == 2 || d.Usage == 6), Open = (b, d) => new LamzuMouse(b, d) } };
    }

    public class LamzuMouse : MakerMouse
    {
        readonly LamzuModels.Model link; LamzuModels.Model model; byte profile; int stage; byte[] table;
        public LamzuMouse(IBus bus, Device d) : base(bus, d, false) { link = model = LamzuModels.Find(d.Vendor, d.Product); }
        protected override string Name { get { return model.Name; } } protected override string Url { get { return model.Url; } }
        /// <summary>
        /// q[1..2] zero, then target (0 receiver, 1 pairing, 2 mouse), length, page, command and data. The reply has a status in place of q[1] and repeats page and command.
        /// A1 done, A0 and A3 not yet, A2 not known to this mouse. Returns what follows the command. Page 0 also holds reset and profile commands, so writing is limited to page 1.
        /// </summary>
        byte[] Ask(int target, int page, int command, int length, params byte[] data) { return Ask(11, target, page, command, length, data); }
        byte[] Ask(int tries, int target, int page, int command, int length, byte[] data)
        {
            if (command < 0x80 && !(page == 1 && new[] { 0, 1, 4, 8, 9, 10 }.Contains(command))) throw new Exception("Command not allowed");
            var q = new byte[65]; q[3] = (byte)target; q[4] = (byte)length; q[5] = (byte)page; q[6] = (byte)command; data.CopyTo(q, 7); if (!pipe.SetFeature(q)) throw new Exception("마우스 응답 없음"); bool no = false;
            for (int i = 0; i < tries; i++)
            {
                Settle.For(i == 0 ? 8 : i < 5 ? 30 : 150); var r = new byte[65]; if (!pipe.GetFeature(r)) continue; bool mine = r[5] == page && r[6] == command; no = r[1] == 0xA2; if (!mine) continue; // an answer to the question before
                if (no) throw new Refused(); if (r[1] == 0xA1) return r.Skip(7).ToArray();
            }
            if (no) throw new Refused(); throw new Exception("마우스 응답 없음");
        }
        byte[] Get(int command, int length = 2) { return Ask(model.Target, 1, command, length, profile); }
        void Set(int command, params byte[] v) { Ask(model.Target, 1, command, v.Length + 1, new[] { profile }.Concat(v).ToArray()); }
        /// <summary>-1 when this mouse does not have the switch.</summary>
        int Flag(int command) { try { int v = Get(command)[1]; return v < 2 ? v : -1; } catch (Refused) { return -1; } }
        static readonly byte[] Codes = { 8, 4, 2, 1, 0x20, 0x40, 0x80 }; static readonly int[] Hz = { 125, 250, 500, 1000, 2000, 4000, 8000 };
        byte[] heights; static readonly byte[] Three3 = { 0x87, 1, 2 }, Two2 = { 1, 2 };
        int Word(int at) { return table[at] << 8 | table[at + 1]; }
        protected override MouseProfile Values()
        {
            if (link.Hub) { var a = Ask(1, 0, 0x8B, 6, 2); var m = LamzuModels.Find(a[2] << 8 | a[3], a[4] << 8 | a[5]); if (m == null || m.Hub) throw new Refused(); model = m; }
            var p = new MouseProfile(); try { profile = Ask(model.Target, 0, 0x85, 1)[0]; } catch (Refused) { profile = 1; } if (profile == 0) profile = 1; if (profile > 8) throw new Refused();
            table = Ask(model.Target, 1, 0x81, 10, profile, (byte)model.Stages); int n = table[1]; stage = Get(0x82)[1]; if (n < 1 || n > model.Stages || stage < 1 || stage > n || model.Luna && table[0] != profile) throw new Refused();
            int split = Flag(0x8D); for (int i = 0; i < n; i++) { int x = Word(2 + i * 4), y = split == 0 ? x : Word(4 + i * 4); if (x < 50 || x > model.Max || y < 50 || y > model.Max) throw new Refused(); if (i == stage - 1) { X = x; Y = y; } } p.DPI = X; // with split axes off the mouse does not use Y
            int z = Get(0x80)[1], hz = z == 0x10 ? 3 : Array.IndexOf(Codes, (byte)z); if (hz < 0) throw new Refused(); p.Polling = Hz[hz];
            heights = model.NoLow ? Two2 : Three3; int h = Array.IndexOf(heights, Get(0x88)[1]); if (h >= 0) p.LOD = h; int a1 = Flag(0x89), b = Flag(0x8A), c = Flag(0x84); p.Motion = a1 == 1; p.Hyper = b == 1; p.Snap = c == 1;
            Describe("lamzu-" + dev.Vendor.ToString("x4") + "-" + dev.Product.ToString("x4") + (link.Hub ? "-" + model.Product.ToString("x4") : ""), false, Steps(50, model.Max, 50), link.Rates, p.Polling, h < 0 ? null : model.NoLow ? new[] { "1 mm", "2 mm" } : new[] { "0.7 mm", "1 mm", "2 mm" }, a1 < 0 || b < 0 ? null : c < 0 ? new[] { "Motion Sync", "Ripple" } : Three); return p;
        }
        /// <summary>Seven tries take about 430 ms.</summary>
        public override Power Battery() { var r = Ask(7, model.Target, 0, 0x83, 2, new byte[0]); return Power.Of(r[1], r[0] < 2 ? r[0] == 1 : (bool?)null); }
        protected override void Write(MouseProfile w, MouseProfile now)
        {
            if (w.DPI != now.DPI)
            {
                var t = table.Skip(1).Take(model.Luna ? 25 : 1 + table[1] * 4).ToArray(); int at = stage * 4 - 3; t[at] = t[at + 2] = (byte)(w.DPI >> 8); t[at + 1] = t[at + 3] = (byte)w.DPI; Set(1, t); // LunaFury takes the whole table, unused stages included
            }
            if (w.Polling != now.Polling) { Set(0, Codes[Array.IndexOf(Hz, w.Polling)]); Settle.For(200); } if (Info.Lods != null && w.LOD != now.LOD) Set(8, heights[w.LOD]); if (Info.Toggles.Length == 0) return;
            if (w.Motion != now.Motion) Set(9, (byte)(w.Motion ? 1 : 0)); if (w.Hyper != now.Hyper) Set(10, (byte)(w.Hyper ? 1 : 0)); if (Info.Toggles.Length == 3 && w.Snap != now.Snap) Set(4, (byte)(w.Snap ? 1 : 0));
        }
    }

    /// <summary>A simulated mouse. Table is what it stores: profile, number of stages, then X and Y of each stage, high byte first.</summary>
    public class SimLamzu : IFake
    {
        public int Vendor = 0x37B0, Pid = 0x10, Paired = 0x3700, Target = 2, Rate = 0x10, Lod = 1, Stage = 2, Cell = 64, Plug = 1; public bool On = true, Deaf, NoSnap; public bool[] Flags = { true, false, false, false }; public List<string> Log = new List<string>();
        public byte[] Table = { 1, 3, 1, 0x90, 1, 0x90, 3, 0x20, 3, 0x20, 6, 0x40, 6, 0x40, 0x0C, 0x80, 0x0C, 0x80, 0x19, 0, 0x19, 0, 0x75, 0x30, 0x75, 0x30 };
        public Device Device { get { return new Device { Path = "sim-lamzu", Name = "LAMZU", Vendor = Vendor, Product = Pid, Page = 0xFFFF, Usage = 0, Feature = 65 }; } } public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimLamzu s; byte[] last = new byte[65]; int wait; public void Dispose() { } public void Write(byte[] m) { throw new Exception("no"); } public byte[] Read(int n) { throw new Exception("no"); } public byte[] Read(int n, int ms) { throw new Exception("no"); }
            public bool GetFeature(byte[] b) { if (!s.On) return false; last.CopyTo(b, 0); if (wait-- > 0) b[1] = 0xA0; return true; }
            public bool SetFeature(byte[] m)
            {
                s.Log.Add(BitConverter.ToString(m, 1, 14)); if (!s.On) return true; var r = (byte[])m.Clone(); r[1] = 0xA1; wait = s.Log.Count % 2; last = r; int t = m[3], g = m[5], c = m[6], v = m[8]; if (m.Length != 65 || m[0] != 0) { r[1] = 0xA2; return true; }
                if (t == 1 && g == 0 && c == 0x8B && m[7] == 2) { r[9] = 0x37; r[10] = 0xB0; r[11] = (byte)(s.Paired >> 8); r[12] = (byte)s.Paired; return true; } if (t != s.Target) { r[1] = 0xA2; return true; }
                if (g == 0 && c == 0x85) { r[7] = s.Table[0]; return true; } if (g == 0 && c == 0x83) { r[7] = (byte)s.Plug; r[8] = (byte)s.Cell; return true; } if (g != 1 || m[7] != s.Table[0]) { r[1] = 0xA2; return true; } int f = new[] { 9, 10, 4, 13 }.ToList().IndexOf(c & 0x7F);
                if (c == 0x81) s.Table.CopyTo(r, 7); else if (c == 1) { if (!s.Deaf) Array.Copy(m, 7, s.Table, 0, m[4]); } else if (c == 0x82) r[8] = (byte)s.Stage; else if (c == 0x80) r[8] = (byte)s.Rate; else if (c == 0) s.Rate = v; else if (c == 0x88) r[8] = (byte)s.Lod; else if (c == 8) s.Lod = v;
                else if (f < 0 || f == 2 && s.NoSnap) r[1] = 0xA2; else if (c >= 0x80) r[8] = (byte)(s.Flags[f] ? 1 : 0); else s.Flags[f] = v == 1; return true;
            }
        }
    }
}
