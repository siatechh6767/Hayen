using System;
using System.Collections.Generic;
using System.Threading;

namespace Hayen
{
    /// <summary>VIA raw HID protocol, versions 9-12 (CIDOO QK61 / QK61 V2).</summary>
    public static class Via
    {
        public static byte[] Ask(IBus bus, Device d, params byte[] payload) { return Exchange(bus, d, payload); }
        static byte[] Exchange(IBus bus, Device d, params byte[] payload)
        {
            if (d == null || !d.IsVia) throw new Exception("VIA interface not verified");
            using (var p = bus.Open(d, true))
            {
                var send = new byte[33];
                Array.Copy(payload, 0, send, 1, Math.Min(32, payload.Length));
                p.Write(send); var until = DateTime.UtcNow.AddMilliseconds(900); int echo = payload[0] == 4 || payload[0] == 5 || payload[0] == 0x12 ? 3 : payload[0] == 8 ? Math.Min(2, payload.Length - 1) : payload[0] == 2 ? 1 : 0; Func<byte[], int, bool> mine = (r, n) => { for (int k = 1; k <= n; k++) if (r[k + 1] != payload[k]) return false; return true; }; // how much of the question these repeat
                for (int i = 0; i < 50; i++)
                {
                    int left = (int)(until - DateTime.UtcNow).TotalMilliseconds; if (left <= 0) break; var got = p.Read(33, left);
                    if (got[1] == payload[0] && mine(got, echo)) return got; if (got[1] == 0xFF && payload.Length > 1 && mine(got, Math.Min(31, payload.Length - 1))) break; // FF: this firmware does not know the command
                } // Windows hands every reply to all programs that have the keyboard open, so answers to VIA or a second Hayen are passed over
                throw new Exception("Unexpected VIA reply");
            }
        }
        public static int Version(IBus b, Device d) { var r = Exchange(b, d, 1); return r[2] << 8 | r[3]; }
        public static int Layers(IBus b, Device d) { return Exchange(b, d, 0x11)[2]; }
        public static uint Options(IBus b, Device d) { var r = Exchange(b, d, 2, 2); if (r[2] != 2) throw new Exception("Unexpected VIA reply"); return (uint)(r[3] << 24 | r[4] << 16 | r[5] << 8 | r[6]); }
        public static int Get(IBus b, Device d, int layer, int row, int col)
        {
            var r = Exchange(b, d, 4, (byte)layer, (byte)row, (byte)col);
            if (r[2] != layer || r[3] != row || r[4] != col) throw new Exception("Unexpected VIA address");
            return r[5] << 8 | r[6];
        }
        public static void Set(IBus b, Device d, int layer, int row, int col, int code)
        {
            int v = Version(b, d);
            if (v < 9 || v > 12) throw new Exception("Unsupported protocol");
            Get(b, d, layer, row, col);
            var r = Exchange(b, d, 5, (byte)layer, (byte)row, (byte)col, (byte)(code >> 8), (byte)code);
            if (r[2] != layer || r[3] != row || r[4] != col) throw new Exception("VIA address mismatch");
            int back; try { back = Get(b, d, layer, row, col); } catch { back = -1; }
            if (back != code) throw new Exception("Read-back verification failed");
        }
        public static byte[] ReadMap(IBus b, Device d, int rows, int cols, int layers)
        {
            int total = rows * cols * layers * 2;
            if (total < 1 || total > 8192) throw new Exception("Invalid matrix size");
            var map = new byte[total];
            for (int o = 0; o < total; o += 28)
            {
                int n = Math.Min(28, total - o);
                var r = Exchange(b, d, 0x12, (byte)(o >> 8), (byte)o, (byte)n);
                if (r[2] != (byte)(o >> 8) || r[3] != (byte)o || r[4] != n) throw new Exception("Keymap read mismatch");
                Array.Copy(r, 5, map, o, n);
            }
            return map;
        }
    }

    public struct MouseProfile
    {
        public int DPI, Polling, LOD; public bool Motion, Hyper, Snap;
        /// <summary>Extra settings by name (Options.cs). Never changed in place, since copies of a profile share it.</summary>
        public Dictionary<string, int> More;
        public int Ask(string key, int other) { int v; return More != null && More.TryGetValue(key, out v) ? v : other; }
        public MouseProfile With(string key, int v) { var m = More == null ? new Dictionary<string, int>() : new Dictionary<string, int>(More); m[key] = v; More = m; return this; }
        public bool SameMore(MouseProfile o) { int a = More == null ? 0 : More.Count, b = o.More == null ? 0 : o.More.Count; if (a != b) return false; if (a > 0) foreach (var m in More) { int v; if (!o.More.TryGetValue(m.Key, out v) || v != m.Value) return false; } return true; }
        public bool Same(MouseProfile o) { return DPI == o.DPI && Polling == o.Polling && LOD == o.LOD && Motion == o.Motion && Hyper == o.Hyper && Snap == o.Snap && SameMore(o); }
    }

    /// <summary>Ninjutso Ten Air feature-report protocol. Every write is read back.</summary>
    public class MouseSession : IDisposable, IPowered
    {
        public static int Pace = 1; // the simulator sets 0 to skip device settle time
        readonly IPipe pipe; readonly Device dev; readonly IBus bus; byte profile, stage; public int Model { get; private set; }
        public bool HasMotion, HasHyper; readonly Extras extras = new Extras(); public MouseInfo Info { get; private set; }

        public MouseSession(IBus bus, Device d)
        {
            if (d == null || !d.IsMouse) throw new Exception("Ten Air 인터페이스 미확인");
            dev = d; this.bus = bus; pipe = bus.Open(d, false);
        }
        public void Dispose() { pipe.Dispose(); }
        static void Wait(int ms) { Thread.Sleep(ms * Pace); }

        static void Write(IPipe to, int size, byte id, byte[] data)
        {
            if (size < data.Length + 1) throw new Exception("지원되지 않는 HID report 크기");
            var b = new byte[size]; b[0] = id; Array.Copy(data, 0, b, 1, data.Length);
            if (!to.SetFeature(b)) throw new Exception("HID feature write 실패");
        }
        void Command(byte cmd, byte prof, params byte[] args)
        {
            if (args.Length > 8) throw new Exception("Invalid args");
            var d = new byte[15]; d[0] = cmd; d[3] = 1; d[5] = (byte)args.Length; d[6] = prof;
            Array.Copy(args, 0, d, 7, args.Length);
            Write(pipe, dev.Feature, 6, d);
        }
        byte[] Read(byte cmd, byte prof, params byte[] args) { return Try(3, cmd, prof, args); }
        byte[] Try(int tries, byte cmd, byte prof, params byte[] args)
        {
            for (int i = 0; i < tries; i++)
            {
                Command(cmd, prof, args);
                Wait(30 + 30 * i);
                var b = new byte[dev.Feature]; b[0] = 6;
                if (!pipe.GetFeature(b) || b[0] != 6 || b[1] != cmd) continue;
                var r = new byte[b.Length - 8]; Array.Copy(b, 8, r, 0, r.Length); return r;
            }
            throw new Exception(string.Format("마우스 응답 없음 (0x{0:x2})", cmd));
        }
        public void Prepare()
        {
            Model = dev.Product;
            if (dev.Product == 0xEB01) // 2.4 GHz receiver: make sure a Ten Air is awake behind it
            {
                var m = Read(0xA7, 0); int model = m[0] | m[1] << 8;
                if (model != 0xE020 && model != 0xEA01) throw new Exception("연결된 마우스 모델 미확인");
                Model = model;
                bool on = false; try { on = Read(0x13, 0)[0] == 1; } catch { }
                if (!on) throw new Exception("마우스 무선 연결 미확인");
            }
            profile = Read(0x10, 0)[0];
            if (profile > 3) throw new Exception("프로필 값 미확인");
            if (profile == 0) profile = 1;
            stage = 0xFF; try { stage = Read(0x1C, profile)[0]; } catch { }
            if (stage > 3) throw new Exception("DPI 단계 미확인");
        }
        public Power Battery() { int n = Read(0x12, profile)[0]; bool? on = null; try { byte c = Read(0x11, profile)[0]; if (c < 3) on = c != 0; } catch { } return Power.Of(n, on); } // a real Ten Air says 2 while it charges on its cable
        int ReadDpi() { var r = Read(4, profile, stage); return ((r[0] | r[1] << 8) + 1) * 50; }
        bool Flag(byte cmd, out bool supported)
        {
            supported = false;
            try { byte v = Read(cmd, profile)[0]; supported = v <= 1; return v == 1; } catch { return false; }
        }
        public MouseProfile Values()
        {
            var p = new MouseProfile();
            p.DPI = ReadDpi(); if (p.DPI > 30000) throw new Exception("DPI 값 미확인");
            int hz = Read(6, profile)[0]; if (hz < 1 || hz > 4) throw new Exception("폴링레이트 미확인");
            p.Polling = 1000 << (hz - 1);
            p.LOD = Read(8, profile)[0]; if (p.LOD > 2) throw new Exception("LOD 미확인");
            p.Motion = Flag(0x0E, out HasMotion);
            p.Hyper = Flag(0x17, out HasHyper);
            extras.Clear(); Option("mode", 0x0B, 0x0C, new[] { 0, 1 }, new[] { "High Speed", "Competitive" }); Option("slam", 0x29, 0x2A, new[] { 0, 1, 2 }, Extra.Three); Option("sleep", 0x18, 0x19, Extra.Minutes(Extra.Range(1, 15)), null, 60);
            return extras.Put(p, Info = new MouseInfo());
        }
        /// <summary>Older firmware may lack one of these and then answers with zeros only; such a setting is not offered.</summary>
        void Option(string key, byte set, byte get, int[] values, string[] names, int unit = 1)
        {
            int v; try { v = Try(1, get, profile)[0]; } catch { return; } extras.Offer(key, v * unit, values, n => SetOption(set, get, (byte)(n / unit)), names);
        }
        void SetDpi(int dpi)
        {
            if (dpi < 50 || dpi > 30000 || dpi % 50 != 0) throw new Exception("DPI 범위 오류");
            if (dev.Pause == null || Model != 0xE020) throw new Exception("DPI 제어 보고서 미지원");
            var hold = new byte[63]; hold[0] = 0x1B; hold[1] = 0x1A; hold[4] = 1;   // pause input
            var free = new byte[63]; free[0] = 0x1C; free[1] = 0x1B; free[4] = 1;   // resume input
            using (var gate = bus.Open(dev.Pause, false))
            {
                Write(gate, dev.Pause.Feature, 3, hold); Wait(30);
                Exception failed = null; int v = dpi / 50 - 1; bool resumed = false;
                try { Command(3, profile, stage, (byte)v, (byte)(v >> 8)); } catch (Exception e) { failed = e; }
                Wait(30);
                for (int i = 0; i < 3 && !resumed; i++) { try { Write(gate, dev.Pause.Feature, 3, free); resumed = true; } catch { } Wait(30); }
                if (!resumed) throw new Exception("입력 복구 응답 실패 · USB 연결을 다시 연결하세요");
                if (failed != null) throw failed;
            }
            if (ReadDpi() != dpi) throw new Exception("DPI 적용 확인 실패");
        }
        void SetOption(byte set, byte get, byte v)
        {
            Command(set, profile, v);
            if (Read(get, profile)[0] != v) throw new Exception(string.Format("설정 적용 확인 실패 (0x{0:x2})", get));
        }
        public void Apply(MouseProfile want, MouseProfile now)
        {
            if (want.DPI != now.DPI) SetDpi(want.DPI);
            if (want.Polling != now.Polling) { byte n = 1; for (int hz = want.Polling; hz > 1000; hz /= 2) n++; SetOption(5, 6, n); }
            if (want.LOD != now.LOD) SetOption(7, 8, (byte)want.LOD);
            if (HasMotion && want.Motion != now.Motion) SetOption(0x0D, 0x0E, (byte)(want.Motion ? 1 : 0));
            if (HasHyper && want.Hyper != now.Hyper) SetOption(0x16, 0x17, (byte)(want.Hyper ? 1 : 0)); extras.Send(want, now);
        }
    }

    /// <summary>In-memory QK61 + Ten Air for tests and "--demo". Never touches USB.</summary>
    public class SimBus : IBus
    {
        public byte[] Map; public int Dpi = 1600, Hz = 1, Lod = 1, Motion = 1, Hyper = 0, Cell = 82, Plug = 0, Mode = 0, Slam = 1, Sleep = 5; public bool Plain; /* older firmware without the extra settings */
        public List<string> Log = new List<string>();
        public bool Keyboard = true, Mouse = true, SharkOn = false; public SimFgg.State Fgg; public SimDeer.State Deer; public SimKeychron Analog; public Dictionary<int, byte[]> Lamp = new Dictionary<int, byte[]> { { 3, new byte[] { 0, 120, 5, 128, 140, 255 } } }; public int Lit; /* VIA lighting channels: brightness, effect, speed, hue, saturation */ public SimLogi.State Logi; public SimAtk.State Atk; public SimRazer.State Razer; public IFake Fake;
        readonly Device logi = new Device { Path = "sim-logi", Name = "USB Receiver", Vendor = 0x046D, Product = 0xC54D, Page = 0xFF00, Usage = 2, Input = 20, Output = 20 };
        readonly Device fgg = new Device { Path = "sim-fgg", Name = "MAD 60 V2", Vendor = 0x28E9, Product = 0x3256, Page = 0xFF87, Usage = 0x20, Input = 64, Output = 64 }, deer = new Device { Path = "sim-deer", Name = "DrunkDeer A75", Vendor = 0x352D, Product = 0x2382, Page = 0xFF00, Usage = 0, Input = 64, Output = 64 };
        readonly Device shark = new Device { Path = "sim-x3", Name = "2.4G Wireless Device", Vendor = 0x1D57, Product = 0xFA60, Page = 0x0B, Usage = 0, Feature = 64, FeatureIds = new[] { 4, 5, 6, 8, 12 } };
        public byte[] SharkSays; public readonly Queue<byte[]> Strays = new Queue<byte[]>(); readonly Device tell = new Device { Path = "sim-x3-tell", Name = "2.4G Wireless Device", Vendor = 0x1D57, Product = 0xFA60, Page = 0x0A, Usage = 0, Input = 6 };
        public int Rows = 5, Cols = 14; public uint LayoutBits; public readonly List<Device> Extra = new List<Device>();
        public Device kb = new Device { Path = "sim-kb", Name = "CIDOO QK61", Vendor = 0x28E9, Product = 0x3008, Page = 0xFF60, Usage = 0x61, Input = 33, Output = 33 };
        readonly Device ms = new Device { Path = "sim-ms", Name = "Ninjutso Ten Air", Vendor = 0x93A, Product = 0xEB01, Page = 0xFF01, Usage = 1, Feature = 16, FeatureIds = new[] { 6 } };
        readonly Device ctl = new Device { Path = "sim-ctl", Name = "Ninjutso Ten Air", Vendor = 0x93A, Product = 0xEB01, Page = 0xFF00, Usage = 1, Feature = 64, FeatureIds = new[] { 3 } }; // same split as the real receiver
        public SimBus()
        {
            Map = new byte[5 * 14 * 4 * 2];
            int[][] k = {
                new[]{41,30,31,32,33,34,35,36,37,38,39,45,46,42}, new[]{43,20,26,8,21,23,28,24,12,18,19,47,48,49},
                new[]{57,4,22,7,9,10,11,13,14,15,51,52,40}, new[]{225,29,27,6,25,5,17,16,54,55,56,229}, new[]{224,227,226,44,230,0x65,228,0x5101} };
            for (int l = 0; l < 4; l++) for (int r = 0; r < 5; r++) for (int c = 0; c < k[r].Length; c++)
                    { int o = ((l * 5 + r) * 14 + c) * 2, v = l == 0 ? k[r][c] : 1; Map[o] = (byte)(v >> 8); Map[o + 1] = (byte)v; }
        }
        /// <summary>Turns the simulated keyboard into another model.</summary>
        public void Become(string name, int vendor, int product, int rows, int cols)
        {
            kb = new Device { Path = "sim-" + product, Name = name, Vendor = vendor, Product = product, Page = 0xFF60, Usage = 0x61, Input = 33, Output = 33 }; Rows = rows; Cols = cols; Map = new byte[rows * cols * 4 * 2];
            for (int i = 0; i < rows * cols * 4; i++) Map[i * 2 + 1] = (byte)(i < rows * cols ? 4 + i % 95 : 1);
        }
        public List<Device> List() { var l = new List<Device>(); if (Keyboard) l.Add(kb); if (Fgg != null) l.Add(fgg); if (Deer != null) l.Add(deer); if (Mouse) { l.Add(ctl); l.Add(ms); } if (SharkOn) { l.Add(shark); if (SharkSays != null) l.Add(tell); } if (Logi != null) l.Add(logi); if (Atk != null) l.Add(Atk.Device); if (Razer != null) l.Add(Razer.Device); if (Fake != null) l.Add(Fake.Device); l.AddRange(Extra); Device.Pair(l); return l; }
        public IPipe Open(Device d, bool ov) { return (d.Made || d.IsHall) && Fake != null ? Fake.Open() : d.IsRazer ? new SimRazer(Razer) : d.IsAtk ? new SimAtk(Atk) : d.IsFgg ? new SimFgg(Fgg) : d.IsDeer ? new SimDeer(Deer) : d.IsLogi ? (IPipe)new SimLogi(Logi) : new P { s = this, d = d }; }
        class P : IPipe
        {
            public SimBus s; public Device d; byte[] reply;
            public void Dispose() { }
            public void Write(byte[] q)
            {
                s.Log.Add("OUT " + BitConverter.ToString(q, 0, 8));
                var r = (byte[])q.Clone(); reply = r;
                if (s.Analog != null && s.Analog.Answer(q, r)) return;
                if (q[1] == 1) { r[2] = 0; r[3] = 12; }
                else if (q[1] >= 7 && q[1] <= 9)
                {
                    byte[] a; if (!s.Lamp.TryGetValue(q[2], out a) || q[1] != 9 && (q[3] < 1 || q[3] > 4)) r[1] = 0xFF; else if (q[1] == 9) s.Lit++; else if (q[1] == 8) { r[4] = a[q[3]]; r[5] = q[3] == 4 ? a[5] : (byte)0; } else { a[q[3]] = q[3] == 2 ? Math.Min(q[4], (byte)22) : q[4]; if (q[3] == 4) a[5] = q[5]; }
                }
                else if (q[1] == 0x11) r[2] = 4;
                else if (q[1] == 2) { r[3] = (byte)(s.LayoutBits >> 24); r[4] = (byte)(s.LayoutBits >> 16); r[5] = (byte)(s.LayoutBits >> 8); r[6] = (byte)s.LayoutBits; }
                else if (q[1] == 4 || q[1] == 5)
                {
                    int o = ((q[2] * s.Rows + q[3]) * s.Cols + q[4]) * 2;
                    if (q[1] == 5) { s.Map[o] = q[5]; s.Map[o + 1] = q[6]; }
                    r[5] = s.Map[o]; r[6] = s.Map[o + 1];
                }
                else if (q[1] == 0x12) Array.Copy(s.Map, q[2] << 8 | q[3], r, 5, q[4]);
            }
            public byte[] Read(int n) { return d == s.tell ? s.SharkSays : d == s.kb && s.Strays.Count > 0 ? s.Strays.Dequeue() : reply; } public byte[] Read(int n, int ms) { return Read(n); }
            public bool SetFeature(byte[] b)
            {
                if (b.Length != d.Feature || Array.IndexOf(d.FeatureIds, b[0]) < 0) return false; // Windows refuses a report the interface does not have
                s.Log.Add("FEAT " + BitConverter.ToString(b, 0, d.IsShark ? 56 : 16));
                if (d.IsShark) return true;
                if (b[0] != 6) return true;
                var r = (byte[])b.Clone(); reply = r; int v = -1;
                switch (b[1])
                {
                    case 0xA7: r[8] = 0x20; r[9] = 0xE0; return true;
                    case 0x13: v = 1; break;
                    case 0x10: v = 1; break;
                    case 0x12: v = s.Cell; break;
                    case 0x11: v = s.Plug; break;
                    case 0x1C: v = 0; break;
                    case 3: s.Dpi = ((b[9] | b[10] << 8) + 1) * 50; break;
                    case 4: int raw = s.Dpi / 50 - 1; r[8] = (byte)raw; r[9] = (byte)(raw >> 8); return true;
                    case 5: s.Hz = b[8]; break;
                    case 6: v = s.Hz; break;
                    case 7: s.Lod = b[8]; break;
                    case 8: v = s.Lod; break;
                    case 0x0D: s.Motion = b[8]; break;
                    case 0x0E: v = s.Motion; break;
                    case 0x16: s.Hyper = b[8]; break;
                    case 0x17: v = s.Hyper; break;
                    case 0x0B: s.Mode = b[8]; break;
                    case 0x29: s.Slam = b[8]; break;
                    case 0x18: s.Sleep = b[8]; break;
                    case 0x0C: case 0x2A: case 0x19: if (s.Plain) { Array.Clear(r, 1, r.Length - 1); return true; } v = b[1] == 0x0C ? s.Mode : b[1] == 0x2A ? s.Slam : s.Sleep; break;
                }
                if (v >= 0) r[8] = (byte)v;
                return true;
            }
            public bool GetFeature(byte[] b) { if (reply == null) return false; Array.Copy(reply, b, b.Length); return true; }
        }
    }
}
