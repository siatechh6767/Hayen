using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>
    /// DrunkDeer keyboards, from two independent published descriptions of the protocol. Most models cannot report their switch settings:
    /// Hayen then shows what it last sent. Only models whose identity is known are controlled, because the key numbering differs.
    /// </summary>
    public class Deer : Magnet
    {
        class Model { public string Name; public int[] Id; public string Keys; public int Fine; } // Fine: firmware from which steps are 0.01 mm up to 2 mm (0 = always, 999 = never); -1 = 0.005 mm model
        const string S75 = "ESC,,F1,F2,F3,F4,F5,F6,F7,F8,F9,F10,F11,F12,DEL,,,,,,,GRV,1,2,3,4,5,6,7,8,9,0,-,=,BSP,,HOM,,,,,,TAB,Q,W,E,R,T,Y,U,I,O,P,[,],\\,,PGU,,,,,,CAP,A,S,D,F,G,H,J,K,L,;,',,ENT,,PGD,,,,,,LSH,,Z,X,C,V,B,N,M,COM,.,/,,RSH,UP,END,,,,,,LCT,LWI,LAL,,,,SPC,,,,RAL,FN,APP,,LFT,DWN,RGT";
        const string G75 = "ESC,F1,F2,F3,F4,F5,F6,F7,F8,F9,F10,F11,F12,PRT,INS,DEL,,,,,,GRV,1,2,3,4,5,6,7,8,9,0,-,=,BSP,,HOM,,,,,,TAB,Q,W,E,R,T,Y,U,I,O,P,[,],\\,,PGU,,,,,,CAP,A,S,D,F,G,H,J,K,L,;,',,ENT,,PGD,,,,,,LSH,,Z,X,C,V,B,N,M,COM,.,/,RSH,UP,,END,,,,,,LCT,LWI,LAL,,,,SPC,,,RAL,FN,,,LFT,DWN,RGT";
        const string G65 = ",,,,,,,,,,,,,,,,,,,,,ESC,1,2,3,4,5,6,7,8,9,0,-,=,BSP,DEL,,,,,,,TAB,Q,W,E,R,T,Y,U,I,O,P,[,],\\,END,,,,,,,CAP,A,S,D,F,G,H,J,K,L,;,',,ENT,PGU,,,,,,,LSH,,Z,X,C,V,B,N,M,COM,.,/,RSH,UP,PGD,,,,,,,LCT,LWI,LAL,,,,SPC,,,RAL,FN,,LFT,DWN,RGT";
        const string G60 = ",,,,,,,,,,,,,,,,,,,,,ESC,1,2,3,4,5,6,7,8,9,0,-,=,BSP,,,,,,,,TAB,Q,W,E,R,T,Y,U,I,O,P,[,],\\,,,,,,,,CAP,A,S,D,F,G,H,J,K,L,;,',,ENT,,,,,,,,LSH,,Z,X,C,V,B,N,M,COM,.,/,,RSH,,,,,,,,LCT,LWI,LAL,,,,SPC,,,,RAL,FN,,RCT";
        static readonly Model[] Models =
        {
            M("A75", S75, 35, 0x0B, 4, 1), M("A75", S75, 35, 0x0B, 1, 1), M("A75 Pro", S75, 17, 0x0B, 4, 3), M("A75 Ultra", S75, -1, 0x0B, 4, 4), M("G75", G75, 13, 0x0B, 4, 5), M("G65", G65, 19, 0x0B, 2, 1), M("G65", G65, 19, 0x0F, 1, 1), M("G65 Lite", G65, 999, 0x0B, 2, 5),
            M("G65", G65, 0, 0x0B, 2, 3), M("G65", G65, 0, 0x0B, 0x10, 1), M("G65", G65, 0, 0x0B, 0x12, 1), M("G60", G60, 21, 0x0B, 3, 1), M("G60", G60, 0, 0x0B, 3, 3),
        };
        static Model M(string name, string keys, int fine, params int[] id) { return new Model { Name = "DrunkDeer " + name, Keys = keys, Fine = fine, Id = id }; }
        static readonly Dictionary<string, int> Named = Table();
        static Dictionary<string, int> Table()
        {
            var t = new Dictionary<string, int>(); for (int i = 0; i < 26; i++) t[((char)(65 + i)).ToString()] = 4 + i; for (int i = 1; i <= 9; i++) t[i.ToString()] = 29 + i; for (int i = 1; i <= 12; i++) t["F" + i] = 57 + i;
            foreach (var s in "0:39 ENT:40 ESC:41 BSP:42 TAB:43 SPC:44 -:45 =:46 [:47 ]:48 \\:49 ;:51 ':52 GRV:53 COM:54 .:55 /:56 CAP:57 PRT:70 INS:73 HOM:74 PGU:75 DEL:76 END:77 PGD:78 RGT:79 LFT:80 DWN:81 UP:82 APP:101 LCT:224 LSH:225 LAL:226 LWI:227 RCT:228 RSH:229 RAL:230".Split(' ')) { int c = s.LastIndexOf(':'); t[s.Substring(0, c)] = int.Parse(s.Substring(c + 1)); } t["FN"] = Codes.Fn; return t;
        }

        // ---- transport ----
        static byte[] Trade(IPipe p, Device d, byte[] q, int cmd, int sub = -1, int ms = 1000)
        {
            var s = new byte[d.Output]; s[0] = 4; Array.Copy(q, 0, s, 1, Math.Min(q.Length, 63)); p.Write(s); return Wait(p, d, cmd, sub, ms);
        }
        static byte[] Wait(IPipe p, Device d, int cmd, int sub, int ms) { for (int i = 0; i < 40; i++) { var r = p.Read(d.Input, ms); if (r[0] == 4 && r[1] == cmd && (sub < 0 || r[2] == sub)) return r; } throw new Exception("키보드 응답 없음"); }
        static byte[] Identity(IPipe p, Device d) { return Trade(p, d, new byte[] { 0xA0, 2 }, 0xA0, 2); }
        static Model Of(byte[] r) { var m = Models.FirstOrDefault(x => x.Id[0] == r[5] && x.Id[1] == r[6] && x.Id[2] == r[7]); if (m == null) throw new Exception("연결된 키보드 모델 미확인"); return m; }

        public static Definition Layout(IBus bus, Device d)
        {
            using (var p = bus.Open(d, true)) { var m = Of(Identity(p, d)); var k = m.Keys.Split(','); var use = new Dictionary<int, int>(); for (int i = 0; i < k.Length; i++) if (k[i] != "") use[i] = Named[k[i]]; return Definition.Standard(m.Name, d, 126, use); }
        }
        public static Board Board(IBus bus, Device d, Definition f)
        {
            using (var p = bus.Open(d, true))
            {
                var r = Identity(p, d); var m = Of(r); bool high = m.Fine < 0, fine = !high && r[8] >= m.Fine; int unit = high ? 5 : fine ? 10 : 100;
                var g = new Deer { unit = unit, high = high, Step = high ? 10 : unit, RtStep = high ? 10 : unit, MinAct = 200, MaxAct = fine ? 2000 : 3300, MinRt = high ? 10 : unit, MaxRt = fine ? 1800 : 3100, WholeBoard = true, Reads = high, ReadsPairs = false, MaxPairs = 7, Modes = new[] { Last }, Raw = new[] { 0 }, ids = f.Keys.Select(Magnet.Id).ToArray() };
                return new Board { Mag = g, State = g.Read(p, d, r), Remap = false };
            }
        }

        // ---- switches ----
        int unit; bool high; int[] ids; const int Keys = 126;
        public override MagState Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) return Read(p, d, Identity(p, d)); }
        MagState Read(IPipe p, Device d, byte[] who)
        {
            bool rapid = who[17] == 1; var s = new MagState { Ids = ids, Tunes = ids.Select(x => new Tune { Act = MaxAct >= 3000 ? 2000 : 1200, Rel = MaxAct >= 3000 ? 2000 : 1200, Down = 300, Up = 300, Rapid = rapid }).ToArray() };
            if (high)
            {
                var a = Pull(p, d, 1, 8); var b = Pull(p, d, 3, 10); var c = Pull(p, d, 4, 11);
                for (int i = 0; i < ids.Length; i++) { int k = ids[i] & 255; s.Tunes[i].Act = s.Tunes[i].Rel = a[k] * unit; s.Tunes[i].Down = b[k] * unit; s.Tunes[i].Up = c[k] * unit; }
            }
            return s;
        }
        static int[] Pull(IPipe p, Device d, byte what, int reply)
        {
            var v = new int[Keys]; var seen = new bool[5]; var r = Trade(p, d, new byte[] { 0xFD, 7, what }, 0xFD, reply);
            while (true) { int n = r[3]; if (n > 4) throw new Exception("키보드 응답 없음"); seen[n] = true; for (int i = 0; i < 30 && n * 30 + i < Keys; i++) v[n * 30 + i] = r[4 + i * 2] | r[5 + i * 2] << 8; if (seen.All(x => x)) return v; r = Wait(p, d, 0xFD, reply, 1000); }
        }
        void Push(IPipe p, Device d, byte sub, Func<Tune, int> pick, MagState s)
        {
            var v = new int[Keys]; int rest = pick(s.Tunes[0]); for (int i = 0; i < Keys; i++) v[i] = rest / unit; for (int i = 0; i < ids.Length; i++) v[ids[i] & 255] = pick(s.Tunes[i]) / unit; // positions without a key follow the first one
            int per = high ? 30 : 59;
            for (int n = 0; n * per < Keys; n++)
            {
                var q = new byte[63]; q[0] = (byte)(high ? 0xFD : 0xB6); q[1] = sub; q[high ? 2 : 3] = (byte)n; for (int i = 0; i < per && n * per + i < Keys; i++) { int x = v[n * per + i]; if (high) { q[3 + i * 2] = (byte)x; q[4 + i * 2] = (byte)(x >> 8); } else q[4 + i] = (byte)x; } Trade(p, d, q, q[0]);
            }
        }
        /// <summary>now is null when nothing is known yet: then everything on the page is sent.</summary>
        public override void Write(IBus bus, Device d, MagState want, MagState now)
        {
            using (var p = bus.Open(d, true))
            {
                var who = Identity(p, d); if (now == null || !want.SameTunes(now)) { Push(p, d, 1, t => t.Act, want); Push(p, d, 4, t => t.Down, want); Push(p, d, 5, t => t.Up, want); }
                bool pairs = now == null || !want.SamePairs(now);
                if (pairs && want.Pairs.Count > 0)
                {
                    var q = new byte[63]; q[0] = 0xFC; q[1] = 1; q[3] = (byte)(want.Pairs.Count * 2); int o = 4; foreach (var x in want.Pairs) { q[o] = (byte)x.A; q[o + 1] = (byte)x.B; q[o + 4] = (byte)x.B; q[o + 5] = (byte)x.A; o += 8; } // each pair is stored in both directions
                    try { Trade(p, d, q, 0xFC, -1, 300); } catch { } // some firmware does not answer this one
                }
                // turbo, dual trigger and matching stay as the keyboard reports them
                bool rapid = want.Tunes[0].Rapid; int mode = (pairs ? want.Pairs.Count > 0 ? 1 : 0 : who[20] & 1) | (who[19] != 0 ? 2 : 0); Trade(p, d, new byte[] { 0xB5, 0, 0x1E, 1, 0, 0, 1, who[16], (byte)(rapid ? 1 : 0), 0, (byte)mode, who[31] }, 0xB5);
                if ((Identity(p, d)[17] == 1) != rapid) throw new Exception("설정 적용 확인 실패");
            }
        }
    }
}
