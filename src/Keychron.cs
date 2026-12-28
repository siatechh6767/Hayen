using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>
    /// Keychron's own commands beside VIA, as published in its open firmware: polling rate, and on HE models the switch profile in use.
    /// Profiles are read raw and unpacked; travel is stored in tenths of a millimetre.
    /// </summary>
    public class Keychron : Magnet
    {
        public static readonly int[] Vendors = { 0x3434, 0x362D };
        int profile, rows, cols, okmc, socd; int[] ids;
        static byte[] Ask(IBus bus, Device d, params byte[] q) { var r = Via.Ask(bus, d, q); if (r[1] != q[0]) throw new Exception("키보드가 요청을 거부함"); return r; }

        public static void Extend(Board b, IBus bus, Device d, Definition f)
        {
            byte flags; try { flags = Ask(bus, d, 0xA2)[3]; } catch { return; } if (flags == 0) return;
            if ((flags & 8) != 0) try { var k = new Keychron(); b.State = k.Start(bus, d, f); b.Mag = k; } catch { b.Mag = null; }
            try { var m = Ask(bus, d, 0xA7, 1); if (m[2] != 1 || (m[6] & 0x20) == 0) return; int now = Rate(bus, d); if (now < 0) return; b.Rate = 8000 >> now; b.Rates = new[] { b.Rate, 1000, 2000, 4000, 8000 }.Distinct().ToArray(); if (b.Rate > 1000) Array.Sort(b.Rates); b.SetRate = SetHz; } catch { }
        }
        static int Rate(IBus bus, Device d) { var r = Ask(bus, d, 0xA7, 13); return r[2] == 13 && r[3] == 0 && r[4] <= 6 ? r[4] : -1; }
        static void SetHz(IBus bus, Device d, int hz)
        {
            int n = 0; while (n < 6 && 8000 >> n != hz) n++; if (8000 >> n != hz) throw new Exception("폴링레이트 미확인"); if (Ask(bus, d, 0xA7, 14, (byte)n)[3] != 0 || Rate(bus, d) != n) throw new Exception("설정 적용 확인 실패");
        }

        MagState Start(IBus bus, Device d, Definition f)
        {
            var i = Ask(bus, d, 0xA9, 0x10); profile = i[3]; rows = f.Rows; cols = f.Cols; okmc = i[7]; socd = i[8]; int size = i[5] | i[6] << 8;
            if (Ask(bus, d, 0xA9, 1)[3] != 4 || profile >= i[4] || rows > 8 || cols > 24 || size != 2 + 4 * (rows * cols + 1) + 30 + 19 * okmc + 3 * socd) throw new Exception("키보드 정보 응답 미확인"); // unknown profile format
            ids = f.Keys.Select(Magnet.Id).ToArray(); MaxPairs = socd; Modes = new[] { Last, Neutral, First, Second, Deeper }; Raw = new[] { 3, 6, 4, 5, 1 }; return Read(bus, d);
        }
        byte[] Raw8(IBus bus, Device d, int at, int size)
        {
            var o = new byte[size]; for (int n = 0; n < size; n += 26) { int c = Math.Min(26, size - n), a = at + n; var r = Ask(bus, d, 0xA9, 0x12, (byte)profile, (byte)a, (byte)(a >> 8), (byte)c); if (r[2] != 0x12 || r[3] != profile || r[4] != (byte)a || r[5] != (byte)(a >> 8) || r[6] != c) throw new Exception("키보드 응답 없음"); Array.Copy(r, 7, o, n, c); } return o;
        }
        // mode 2 bits, actuation 6, press sensitivity 6, release sensitivity 6, advanced mode 4, its data 8
        static Tune Unpack(uint v) { int a = (int)(v >> 2 & 63) * 100; return new Tune { Act = a, Rel = a, Rapid = (v & 3) == 2, Down = Math.Max(100, (int)(v >> 8 & 63) * 100), Up = Math.Max(100, (int)(v >> 14 & 63) * 100) }; }
        public override MagState Read(IBus bus, Device d)
        {
            if (Ask(bus, d, 0xA9, 0x10)[3] != profile) throw new Exception("키보드에서 프로필이 바뀌었습니다. 다시 검색하세요.");
            var k = Raw8(bus, d, 0, 4 * (rows * cols + 1)); Func<int, uint> at = n => BitConverter.ToUInt32(k, n * 4); uint all = at(0); var s = new MagState { Ids = ids, Tunes = new Tune[ids.Length] };
            for (int n = 0; n < ids.Length; n++) { uint v = at(1 + (ids[n] >> 8) * cols + (ids[n] & 255)); s.Tunes[n] = Unpack((v & 3) == 0 ? all : v); }
            var p = Raw8(bus, d, k.Length + 19 * okmc, 3 * socd);
            for (int n = 0; n < socd; n++) { int m = ModeOf(p[n * 3 + 2]); if (p[n * 3 + 2] == 2) m = 4; if (p[n * 3 + 2] == 0 || m < 0) continue; s.Pairs.Add(new Pair { A = (p[n * 3] & 7) << 8 | p[n * 3] >> 3, B = (p[n * 3 + 1] & 7) << 8 | p[n * 3 + 1] >> 3, Mode = m, Slot = n }); }
            return s;
        }
        void Do(IBus bus, Device d, params byte[] q) { var r = Ask(bus, d, q); if (r[3] != 0) throw new Exception("키보드가 요청을 거부함"); }
        public override void Write(IBus bus, Device d, MagState want, MagState now)
        {
            var todo = Enumerable.Range(0, ids.Length).Where(n => !want.Tunes[n].Same(now.Tunes[n]));
            foreach (var g in todo.GroupBy(n => want.Tunes[n]))
            {
                var q = new byte[32]; q[0] = 0xA9; q[1] = 0x14; q[2] = (byte)profile; q[3] = (byte)(g.Key.Rapid ? 2 : 1); q[4] = (byte)(g.Key.Act / 100); q[5] = (byte)(g.Key.Down / 100); q[6] = (byte)(g.Key.Up / 100);
                foreach (int n in g) { int o = 8 + (ids[n] >> 8) * 3, c = ids[n] & 255; q[o + c / 8] |= (byte)(1 << c % 8); } Do(bus, d, q);
            }
            if (!want.SamePairs(now))
            {
                foreach (var p in now.Pairs.Where(p => !want.Pairs.Any(p.Same))) Do(bus, d, 0xA9, 0x16, (byte)profile, 0, 0, 0, 0, (byte)p.Slot, 0); // untouched pairs keep their slot and exact type
                var kept = now.Pairs.Where(p => want.Pairs.Any(p.Same)).Select(p => p.Slot).ToList(); int n = 0;
                foreach (var p in want.Pairs.Where(p => !now.Pairs.Any(p.Same))) { while (kept.Contains(n)) n++; if (n >= socd) throw new Exception("고급 키 공간이 가득 찼습니다."); Do(bus, d, 0xA9, 0x16, (byte)profile, (byte)(p.A >> 8), (byte)p.A, (byte)(p.B >> 8), (byte)p.B, (byte)n++, (byte)Raw[p.Mode]); }
            }
            Do(bus, d, 0xA9, 0x1F, (byte)profile);
        }
    }
}
