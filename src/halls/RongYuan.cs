using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>
    /// Akko, MonsGeek, Veekos and Attack Shark magnetic keyboards on RongYuan firmware: 64-byte feature reports without a report id.
    /// Many other keyboards share these USB numbers, so only the identify question is sent until the 32-bit model number is known.
    /// </summary>
    public static class RongYuanHalls
    {
        public const string Akko = "https://web.akkogear.com/", Mons = "https://web.monsgeek.com/", Shark = "https://attackshark.com/";
        static readonly int[] A = { 0x4015, 0x4035, 0x5009, 0x5029, 0x502E, 0x502F, 0x5030 }, B = { 0x0001, 0x0009, 0x0016, 0x0040 }; // cables only; receivers have other numbers
        static bool Shape(Device d) { return d.Page == 0xFFFF && d.Usage == 2 && d.Feature == 65; }
        static Hall Make(string url, Func<Device, bool> owns) { return new Hall { Url = url, Owns = d => Shape(d) && owns(d), Layout = RongYuanKeys.Layout, Board = RongYuanKeys.Board }; }
        public static readonly Hall[] List = { Make(Shark, d => d.Vendor == 0x3151 && d.Product == 0x502D), Make(Akko, d => d.Vendor == 0x3151 && A.Contains(d.Product) || d.Vendor == 0x38EE && B.Contains(d.Product)) }; // 39AB:9016 comes here by way of the Epomaker driver, which has the same number
    }

    /// <summary>Reset, calibration, flash erase and firmware commands are not implemented on purpose.</summary>
    public class RongYuanKeys : Magnet
    {
        /// <summary>Generation, "many colours" number and slowest speed; longest travel in 0.1 mm; top polling rate in kHz | model number and name.
        /// R: distance unit follows the firmware version. Z: the keyboard states its unit. Y: older generation, 0.1 mm. E: named only.</summary>
        static readonly string[] Table = {
            "Y75 40 1|847 Akko MOD007B V3 HE|1304 Akko MOD007PC-CX|1325 MonsGeek M1 HES|1367 Akko MOD007B-HE|1400 MonsGeek M3W HES|1433 MonsGeek MG75S|1453 MonsGeek M1W HE|1477 Akko 5087S JP|1491 Akko 5087B HE|1498 Akko MOD007B ISO HE|1499 MonsGeek M1W ISO HE|1500 Akko MOD007B ISO HE|1501 MonsGeek M1 ISO HE|1540 Akko 3061S HE US|1570 Akko MOD007S HE|1574 Akko 5075S HE JP|1579 Akko MOD007 ISO HE|1583 Akko MOD007PC-CX|1584 Akko MOD007B-HE|1604 MonsGeek M1W HE|1637 Akko MOD007B HE PC|1674 MonsGeek MG75S HE|1696 Akko MOD007B HE|1697 Akko MOD007B ISO HE|1777 MonsGeek M1W ISO HE|1778 Akko MOD007B ISO HE|1783 Akko 3061S HE|1791 Akko 3061S HE|1878 Akko 3061S BR HE|1890 Akko 5075B HE|1937 MonsGeek MG75B HE|2043 Akko 3061S ISO HE|3160 Akko MOD007B HE|3161 Akko MOD007B HE",
            "Y85 40 8|1466 Attack Shark K85",
            "R74 34 8|2247 MonsGeek M1 V5 TMR|2304 MonsGeek FUN60 PRO|2305 MonsGeek FUN60 PRO|2306 MonsGeek FUN60 MAX|2307 MonsGeek FUN60 Ultra|2352 MonsGeek FUN60 Ultra|2381 MonsGeek FUN60 Ultra|2387 MonsGeek FUN60 Ultra|2453 Akko MOD007 V5 HE|2464 MonsGeek FUN60 PRO|2536 MonsGeek M1 V5 TMR|2600 MonsGeek FUN60 PRO|2679 MonsGeek M1 V5 TMR|2683 Akko MOD007S V3 HE|2721 MonsGeek Verve68|2782 Akko TAC75 HE|2785 MonsGeek FUN60 PRO|2807 Akko 5075 V3 HE|2819 MonsGeek M1 V5 HE|2829 Akko 5087 V3 HE|2832 Veekos Shine60|2836 Veekos Shine60|2839 Akko MOD007 V5 HE|2845 MonsGeek M2 V5 HE|2871 Akko MOD007B V3 HE US|2872 Akko MOD007B V3 HE ISO|2874 MonsGeek M3 V5 HE|2949 MonsGeek M1 V5 TMR|3052 Akko FUN60 KizunaAI SE|3091 MonsGeek FUN68|3099 MonsGeek Verve68|3113 Akko MOD007 V5 HE|3129 Akko 5075 V3 HE|3131 Akko 5087 V3 HE|3162 Akko MOD68|3163 Akko MOD68|3269 MonsGeek Shine68|3270 MonsGeek Shine68|3299 MonsGeek FUN60 MAX|3321 Akko MOD007S V3 HE US|3322 Akko MOD007S V3 HE UK|3341 Akko MOD68 ISO|3378 Akko MOD68 ISO|3397 Akko MOD68|3401 Akko MOD007 V5 HE|3402 Akko MOD007 V5 HE|3424 Akko 5087 V3 TMR|3429 MonsGeek FUN68 ISO|3460 MonsGeek Verve68T|3463 MonsGeek Verve68|3640 Akko 5087 V5 HE|3643 Akko 5075 V5 HE|3800 Akko 5075 V5 TMR|3813 Akko 5087 V5 TMR|3906 MonsGeek FUN60 MAX|4158 MonsGeek M1 V5 TMR ISO|4372 MonsGeek FUN60 PRO ISO",
            "R84 33 8|2268 Attack Shark X65 HE|2270 Attack Shark X68 HE|2308 Attack Shark X65 Pro|2356 Attack Shark X82 Pro HE|2370 Attack Shark X68 Pro HE|2472 Attack Shark X68 HE|2552 Attack Shark K85|2633 Attack Shark Beat75|2650 Attack Shark X68 Ultra|2660 Attack Shark X87 Ultra|2755 Attack Shark X68 Max|2756 Attack Shark R75 Pro HE|2769 Attack Shark X85 Ultra|2792 Attack Shark X96 HE|2793 Attack Shark R86 Pro HE|2798 Attack Shark R82 Pro HE|2833 Attack Shark X68 Ultra|2844 Attack Shark R82 HE|2852 Attack Shark X87 Ultra|2901 Attack Shark X68 Pro HE|2902 Attack Shark X68 HE|2929 Attack Shark X60|2938 Attack Shark X65 Pro|2942 Attack Shark X65|2964 Attack Shark X96 HE|2968 Attack Shark R85 Ultra|2978 Attack Shark K85 Pro HE|2982 Attack Shark R86 Pro HE|3086 Attack Shark X82 HE",
            "R74 34 1|2299 MonsGeek FUN60|4294 MonsGeek FUN60 PRO",
            "R74 33 8|2581 Akko Mineral 02|2585 MonsGeek M3 V5|2601 MonsGeek M2 V5|2619 Akko Gem 02|2648 MonsGeek FUN75|2704 Akko MOD007S V3 HE UK|2811 MonsGeek FUN68|2881 Akko K0039|2885 Akko Mineral 02|2903 Akko Mineral 01|3105 Akko Armor Alice|3187 Akko FUN87 KizunaAI PE|3200 Akko TAC87|3273 Akko Gem 02|3275 Akko Gem 01|3722 MonsGeek FUN60 PRO ISO|3785 Akko 5075 V5 TMR|3791 Akko 5087 V5 TMR|3827 Akko 5087 V5 TMR ISO|3842 Akko MOD007 V5 TMR|4088 MonsGeek FUN87 HE|4211 MonsGeek M1 V5 TMR ISO|4212 MonsGeek M1 V5 TMR|4341 Akko MOD007 PC HE",
            "R73 34 8|2743 Akko RAY68|2924 Akko RAY68",
            "E 0 0|2935 Attack Shark X82 Pro HE|3123 Attack Shark R85 HE|3221 Attack Shark X820 Pro|3334 Attack Shark K85|3650 Attack Shark R68 HE|4030 Akko KF105|4031 Akko KF106|4049 Akko RAID 75 HE|4176 Akko KF105 TMR|4177 Akko KF106 TMR",
            "Z74 34 8|3300 Akko M1 V5 HE|3357 Akko 5075 V3 HE|3359 Akko 5087 V3 HE|3782 Akko 5087 V5 HE|3900 Akko 5087 V5 HE|3951 Akko 5075 V5 HE-B",
            "Z74 33 8|3773 Akko 5108 V5 HE|3779 Akko 5075 V5 HE|3815 Akko MOD68 HE|3820 Akko MOD68 HE|3869 Akko 5108 V5 HE|3956 Akko 5098 V5 HE|3964 Akko 5075 V5 HE ISO|4060 Akko 5075 V5 HE ISO|4134 Akko 5075 V5 HE|4208 Akko 5098 V5 TMR",
            "R84 34 8|3853 MonsGeek FUN60 Ultra TMR",
            "R74 33 1|4180 MonsGeek FUN60 Pro JP",
            "Z74 33 1|4466 Akko 5075 V5 HE ISO|4467 Akko 5075 V5 HE ISO"
        };
        class Info { public int Id, Version, Many, Slow, Max, Top, Unit; public char Kind; public string Name; public string Url { get { return Name.StartsWith("Attack") ? RongYuanHalls.Shark : Name.StartsWith("Akko") ? RongYuanHalls.Akko : RongYuanHalls.Mons; } } }
        static Info Look(int id)
        {
            string s = id + " "; foreach (var row in Table) { var q = row.Split('|'); var hit = q.Skip(1).FirstOrDefault(x => x.StartsWith(s)); if (hit == null) continue; var h = q[0].Split(' '); return new Info { Id = id, Kind = h[0][0], Many = h[0].Length > 1 ? h[0][1] - '0' : 0, Slow = h[0].Length > 2 ? h[0][2] - '0' : 0, Max = int.Parse(h[1]) * 100, Top = int.Parse(h[2]) * 1000, Name = hit.Substring(s.Length) }; }
            return null;
        }

        // ---- transport ----
        const int Slots = 128; static readonly byte[] Allowed = { 0x80, 0x83, 0x84, 0x85, 0x87, 0x89, 0x8A, 0x8F, 0xE5, 0xE6, 0x03, 0x07, 0x65, 0x0A };
        static void Send(IPipe p, params byte[] m)
        {
            if (Array.IndexOf(Allowed, m[0]) < 0) throw new Exception("Command not allowed");
            var b = new byte[65]; Array.Copy(m, 0, b, 1, m.Length); int at = m[0] == 7 ? 8 : 7, sum = 0; for (int i = 0; i < at; i++) sum += b[1 + i]; b[1 + at] = (byte)(255 - (sum & 255)); if (!p.SetFeature(b)) throw new Exception("키보드가 요청을 거부함");
        }
        static byte[] Fetch(IPipe p) { var b = new byte[65]; return p.GetFeature(b) ? b.Skip(1).ToArray() : null; }
        /// <summary>For questions whose answer starts with the command. Older answers may still be waiting.</summary>
        static byte[] Ask(IPipe p, params byte[] m) { for (int i = 0; i < 4; i++) { Send(p, m); Settle.For(15); var r = Fetch(p); if (r != null && r[0] == m[0]) return r; Settle.For(35); } throw new Exception("키보드 응답 없음"); }
        /// <summary>Tables come back bare, so an answer counts only when it arrives twice in a row.</summary>
        static byte[] Page(IPipe p, params byte[] m)
        {
            byte[] was = null; for (int i = 0; i < 6; i++) { Send(p, m); Settle.For(15); var r = Fetch(p); if (r != null && was != null && r.SequenceEqual(was)) return r; was = r; if (r == null) Settle.For(35); } throw new Exception("키보드 응답 없음");
        }
        static int U16(byte[] b, int i) { return b[i] | b[i + 1] << 8; }
        static Info Who(IPipe p) { var r = Ask(p, 0x8F); var i = Look(U16(r, 1) | U16(r, 3) << 16); if (i != null) i.Version = U16(r, 7); return i; }
        static void Same(IPipe p, Info was) { var i = Who(p); if (i == null || i.Id != was.Id || i.Version != was.Version) throw Hall.Odd(); }

        // ---- who and what ----
        public static Definition Layout(IBus bus, Device d)
        {
            using (var p = bus.Open(d, true))
            {
                var i = Who(p); if (i == null) throw new Hall.Elsewhere(null, ""); bool old = i.Kind == 'Y'; int at = old ? Ask(p, 0x85)[1] : Profile(p); if (at > 15) throw Hall.Odd(); var use = new Dictionary<int, int>();
                for (int n = 0; n < 8; n++)
                {
                    var m = old ? Page(p, 0x89, (byte)(at / 4 * 4), (byte)n) : Page(p, 0x8A, (byte)at, 0xFF, (byte)n, 0);
                    for (int k = 0; k < 16; k++) { int o = k * 4; if (m[o] == 10 && m[o + 1] == 1 && m[o + 2] == 0 && m[o + 3] == 0) use[n * 16 + k] = Codes.Fn; else if (m[o] == 0 && m[o + 1] == 0 && m[o + 3] == 0 && Codes.Basic(m[o + 2])) use[n * 16 + k] = m[o + 2]; } // anything else is a knob, a media key or a macro
                }
                var own = Factory(i.Id); if (own != null && use.Keys.All(own.ContainsKey)) use = own.Where(x => x.Value != 255).ToDictionary(x => x.Key, x => x.Value); // where the keys really are, whatever they do now
                var f = Definition.Standard(i.Name, d, Slots, use); f.Model = i.Id.ToString(); f.Safe = i.Id == 2704 && i.Version >> 8 == 5; return f; // changes were confirmed on this board with firmware 5.09
            }
        }
        static int Profile(IPipe p) { int at = Ask(p, 0x84)[1]; if (at > 3) throw Hall.Odd(); return at; }
        /// <summary>Which key sits at which number when the keyboard leaves the factory, or null when that is not known.
        /// Two hexadecimal digits per number: 00 no key, 01 Fn, FF a knob or media key, which is not drawn.</summary>
        static Dictionary<int, int> Factory(int id)
        {
            foreach (var row in Places) { int c = row.IndexOf('|'); if (!row.Substring(0, c).Split(' ').Contains(id.ToString())) continue; var o = new Dictionary<int, int>(); for (int n = 0; c + 1 + n * 2 < row.Length; n++) { int v = Convert.ToInt32(row.Substring(c + 1 + n * 2, 2), 16); if (v != 0) o[n] = v == 1 ? Codes.Fn : v; } return o; }
            return null;
        }
        static readonly string[] Places = {
            "2247 2679|29352B39E1E03A1E140400003B1F1A161DE33C2008071BE23D21150906003E22170A19003F231C0B052C4024180D110041250C0E10004226120F36E6432713333701442D2F3438E4452E3000E5504C2A31285251004A4B4E4D4FFFFFFF000000FFFF",
            "2304 2305 2306 2381 2387 2464 2600 2785 3299 2299 4294|00292B39E1E0001E14040000001F1A161DE3002008071BE20021150906000022170A190000231C0B052C0024180D110000250C0E10000026120F36000027133337E6002D2F343801002E3000E565002A312800E4",
            "2307 2352|00292B39E1E0001E14040000001F1A161DE3002008071BE20021150906000022170A190000231C0B052C0024180D110000250C0E10000026120F36E6002713333701002D2F343865002E3000E5E4002A3128",
            "2453|29352B39E1E03A1E14041DE33B1F1A161BE23C20080706003D21150919003E22170A052C3F231C0B11004024180D100041250C0E36004226120F37004327133338E6442D2F34E501452E30000050002A31285251004C4A4B4E4FFFFFFF000000FFFFFF",
            "2536|29352B39E1E03A1E140464003B1F1A161DE33C2008071BE23D21150906003E22170A19003F231C0B052C4024180D110041250C0E10004226120F36E6432713333701442D2F3438E4452E3032E5504C2A00285251004A4B4E4D4FFFFFFF000000FFFF",
            "2683 2871|29352B39E1E03A1E140400003B1F1A161DE33C2008071BE23D21150906003E22170A19003F231C0B052C4024180D110041250C0E10004226120F36E6432713333701442D2F3438E4452E3000E5504C2A31285251004A4B4E4D4FFFFFFF",
            "2721 3091 3099 3162 3163 3269 3270 3460 3463 2811 2743 2924 3815 3820|00292B39E1E0001E140400E3001F1A161DE2002008071B000021150906000022170A190000231C0B052C0024180D110000250C0E10000026120F36E6002713333701002D2F3438E4002E3000E550002A31285251004A4C4B4E4F",
            "2782 3321 3322|29352B39E1E03A1E140464003B1F1A161DE33C2008071BE23D21150906003E22170A19003F231C0B052C4024180D110041250C0E10004226120F36E6432713333701442D2F3438E4452E3032E5504C2A31285251494A4B4E4D4F",
            "2807 2819 2949 3129 3643 3800 4212 3300 3357 3951 3779|29352B39E1E03A1E140400E33B1F1A161DE23C2008071B003D21150906003E22170A19003F231C0B052C4024180D110041250C0E10004226120F36E6432713333701442D2F3438E4452E3000E5504C2A31285251004A4B4E4D4FFFFFFF000000FFFF",
            "2829 3131|29352B39E1E03A1E140400E33B1F1A161DE23C2008071B003D21150906003E22170A19003F231C0B052C4024180D110041250C0E10004226120F36E64327133337E7442D2F343801452E3000E5E4FF2A3128005046494C484E51474A4D4B524F",
            "2832 2836|00292B39E1E0001E140400E3001F1A161DE2002008071B000021150906000022170A190000231C0B052C0024180D110000250C0E10000026120F36000027133337E6002D2F343801002E3000E565002A312800E4",
            "2839 3113 3401 3402|29352B39E1E03A1E140400E33B1F1A161DE23C2008071B003D21150906003E22170A19003F231C0B052C4024180D110041250C0E10004226120F36004327133337E6442D2F343801452E3000E550002A31285251004C4B4E4D4FFFFFFF000000FFFFFF",
            "2845|29352B39E1E03A1E140400E33B1F1A161DE23C2008071B003D21150906003E22170A19003F231C0B052C4024180D110041250C0E10E64226120F3601432713333750442D2F343851452E3000E54F4C2A312852624A535F5C59634D54605D5A004B55615E5B004E56570058",
            "2872 2704|29352B39E1E03A1E140464003B1F1A161DE33C2008071BE23D21150906003E22170A19003F231C0B052C4024180D110041250C0E10004226120F36E6432713333701442D2F3438E4452E3032E5504C2A00285251004A4B4E4D4FFFFFFF",
            "2874|29352B39E1E03A1E140400E33B1F1A161DE23C2008071B003D21150906003E22170A19003F231C0B052C4024180D110041250C0E10004226120F36E64327133337E7442D2F343801452E3000E5E4002A3128005046494C485251474A4D4B4E4F",
            "3052 4180|00292B39E1E0001E140400E3001F1A161DE2002008071B8B0021150906000022170A190000231C0B05000024180D112C00250C0E10000026120F368A002713333788002D2F3438E6002E30328701002A8928E5E4",
            "3341 3378 3429|00292B39E1E0001E140464E3001F1A161DE2002008071B000021150906000022170A190000231C0B052C0024180D110000250C0E10000026120F36E6002713333701002D2F3438E4002E3032E550002A00285251004A4C4B4E4F",
            "3397|292B39E1E0001E140400E3001F1A161DE2002008071B000021150906000022170A190000231C0B052C0024180D110000250C0E10000026120F36E6002713333701002D2F3438E4002E3000E550002A31285251004A4C4B4E4F",
            "3424 3791 4088 3782|29352B39E1E03A1E140400E33B1F1A161DE23C2008071B003D21150906003E22170A19003F231C0B052C4024180D110041250C0E10004226120F36E64327133337E7442D2F343801452E3000E5E4FF2A3128005046494C485251474A4D4B4E4F",
            "3640|29352B39E1E03A1E140400E33B1F1A161DE23C2008071B2C3D21150906E63E22170A19E73F231C0B05014024180D11E441250C0E10504226120F3651432713333747442D2F34384A452E3000E54DFF2A3128524B46494C484E4F",
            "3813 3900|29352B39E1E03A1E140400E33B1F1A161DE23C2008071B003D21150906003E22170A19003F231C0B052C4024180D110041250C0E10004226120F36E6432713333765442D2F343801452E3000E5E4FF2A3128005046494C485251474A4D4B4E4F",
            "3906|00292B39E1E0001E14040000001F1A161DE3002008071BE20021150906000022170A190000231C0B052C0024180D110000250C0E10000026120F36000027133337E6002D2F343801002E3000E5E7002A312800E4",
            "4158 3785 4211 3964 4060 4134 4466 4467|29352B39E1E03A1E140464E33B1F1A161DE23C2008071B003D21150906003E22170A19003F231C0B052C4024180D110041250C0E10004226120F36E6432713333701442D2F3438E4452E3032E5504C2A00285251004A4B4E4D4FFFFFFF000000FFFF",
            "4372 3722|00292B39E1E0001E14046400001F1A161DE3002008071BE20021150906000022170A190000231C0B052C0024180D110000250C0E10000026120F36000027133337E6002D2F343801002E3032E565002A002800E4",
            "3187|29352B39E1E03A1E140400E33B1F1A161DE23C2008071B8B3D21150906003E22170A19003F231C0B052C4024180D110041250C0E108A4226120F36884327133337E6442D2F343801452E303287E42A890028E55046494C485251474A4D4B4E4F",
            "3827|29352B39E1E03A1E140464E33B1F1A161DE23C2008071B003D21150906003E22170A19003F231C0B052C4024180D110041250C0E10004226120F36E64327133337E7442D2F343801452E3000E5E4FF2A3228005046494C485251474A4D4B4E4F",
            "3842|29352B39E1E03A1E140400E33B1F1A161DE23C2008071B003D21150906003E22170A19003F231C0B052C4024180D110041250C0E10004226120F36004327133337E6442D2F343801452E3000E550002A31285251004C4A4B4E4FFFFFFF000000FFFFFF",
            "4341|29352B39E1E03A1E140400E33B1F1A161DE23C2008071B003D21150906003E22170A19003F231C0B052C4024180D110041250C0E10004226120F36E6432713333701442D2F3438E4452E3000E5504C2A31285251004A4B4E4D4FFFFFFF",
            "3359|29352B39E1E03A1E140400E33B1F1A161DE23C2008071B2C3D21150906E63E22170A19E73F231C0B05014024180D11E441250C0E10504226120F3651432713333747442D2F34384A452E3000E54DFF2A3128524B46494C484E4FFFFFFF000000FFFF",
            "3773|29352B39E1E03A1E140400E33B1F1A161DE23C2008071B003D21150906003E22170A19003F231C0B052C4024180D11E641250C0E10E74226120F36014327133337E4442D2F343850452E3028E551462A31FF524F47494CFFFF53484A4DFF4B545863625B5A595E5D5C5761605F4E5655",
            "3869|29352B39E1E03A1E140400E33B1F1A161DE23C2008071B003D21150906003E22170A19003F231C0B052C4024180D11E641250C0E10654226120F36014327133337E4442D2F343850452E3028E551462A31FF524F47494CFFFF53484A4DFF4B545863625B5A595E5D5C5761605F4E5655",
            "3956 4208|29352B39E1E0001E140400E33A1F1A161DE23B2008071B003C21150906003D22170A19003E231C0B052C3F24180D110040250C0E10004126120F36E6422713333701432D2F343800442E3000E550452A312852514C494B4E004F00535F5C5954605D5A6255615E5B63565758FFFFFF000000FFFFFF",
            "3853|00292B39E1E0001E140400E3001F1A161DE2002008071B000021150906000022170A190000231C0B052C0024180D110000250C0E10000026120F36E6002713333701002D2F343865002E3000E5E4002A3128"
        };
        /// <summary>Micrometres per count, or 0 when the sources leave it open.</summary>
        static int Unit(IPipe p, Info i)
        {
            if (i.Kind == 'Y') return i.Version >= 0x200 ? 100 : 0; if (i.Id == 2844) return 5; // measured on that board
            if (i.Kind == 'Z') { byte[] r; try { r = Ask(p, 0xE6); } catch { return 0; } return r[1] != 0xAA ? 0 : r[2] == 0 ? 10 : r[2] == 1 ? 5 : r[2] == 2 ? 1 : 0; } if (i.Kind != 'R') return 0;
            Func<int, int> by = v => v >= 0x500 ? 5 : v >= 0x300 ? 10 : 100; int radio; try { radio = U16(Ask(p, 0x80), 1); } catch { radio = 0; } return radio != 0 && radio != 0xFFFF && by(radio) != by(i.Version) ? 0 : by(i.Version); // the maker's page looks at the radio version first
        }
        public static Board Board(IBus bus, Device d, Definition f)
        {
            using (var p = bus.Open(d, true))
            {
                var i = Who(p); if (i == null || i.Id.ToString() != f.Model) throw Hall.Odd(); var b = new Board { Url = i.Url, View = true }; i.Unit = Unit(p, i); if (i.Unit == 0) return b; bool old = i.Kind == 'Y';
                var m = new RongYuanKeys { info = i, ids = f.Keys.Select(Magnet.Id).ToArray(), Step = i.Unit == 1 ? 10 : i.Unit, MaxAct = i.Max, MaxRt = 2000, MaxDead = 1000, HasRelease = true, HasBottom = true }; m.RtStep = m.Step; m.MinRt = Math.Max(10, i.Unit); if (old) m.MaxPairs = 0; else { m.Modes = new[] { Last }; m.Raw = new[] { 0 }; }
                var s = m.Read(p); var mid = s.Tunes.Select(t => t.Act).OrderBy(x => x).ElementAt(s.Tunes.Length / 2); if (mid < 50 || mid > i.Max + 200) return b; // the unit cannot be right
                b.Mag = m; b.State = s; if (old) return b; b.View = false; // the older generation is shown only
                var own = Factory(i.Id); if (own != null && (!f.Safe || i.Version == 0x509) && f.Keys.Count == own.Count(x => x.Value != 255) && f.Keys.All(k => own.ContainsKey(k.Col) && k.Label == Codes.Short(own[k.Col]))) b.Keys = new RongYuanMap { info = i }; // only when the drawing shows the real places
                int hz = Ask(p, 0x83)[2]; if (hz <= 6) { b.Rate = 8000 >> hz; b.Rates = new[] { 125, 250, 500, 1000, 2000, 4000, 8000 }.Where(x => x <= Math.Max(i.Top, b.Rate)).ToArray(); b.SetRate = (u, x, v) => Rate(u, x, i, v); }
                var z = new Glow(i); b.Zones.Add(z); b.Lights.Add(z.From(Ask(p, 0x87))); return b;
            }
        }
        static void Rate(IBus bus, Device d, Info i, int hz)
        {
            int n = 0; while (n < 6 && 8000 >> n != hz) n++; if (8000 >> n != hz) throw new Exception("폴링레이트 미확인"); int was;
            using (var p = bus.Open(d, true)) { Same(p, i); was = Ask(p, 0x83)[2]; if (was == n) return; Send(p, 3, 0, (byte)n); }
            for (int t = 0; t < 10; t++) { Settle.For(320); try { using (var p = bus.Open(d, true)) { Same(p, i); if (Ask(p, 0x83)[2] == n) return; } } catch { } } // it may reconnect meanwhile
            try { using (var p = bus.Open(d, true)) { Same(p, i); Send(p, 3, 0, (byte)was); } } catch { } throw new Exception("폴링레이트 미확인");
        }

        // ---- switches ----
        Info info; int[] ids; static readonly int[] Wide = { 0, 1, 2, 3, 6 }; const int Kind = 7, Mate = 9, Snap7 = 7;
        /// <summary>All per-key tables: press, release, rapid press, rapid release, bottom dead zone, job and SOCD partner.</summary>
        int[][] Load(IPipe p)
        {
            var t = new int[10][]; bool old = info.Kind == 'Y';
            foreach (int s in Wide.Concat(old ? new[] { Kind } : new[] { Kind, Mate })) { bool two = !old && Wide.Contains(s); t[s] = new int[Slots]; for (int n = 0; n < (two ? 4 : 2); n++) { var r = Page(p, 0xE5, (byte)s, 1, (byte)n); for (int k = 0; k < (two ? 32 : 64); k++) t[s][n * (two ? 32 : 64) + k] = two ? U16(r, k * 2) : r[k]; } }
            return t;
        }
        public override MagState Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) { Same(p, info); return Read(p); } }
        MagState Read(IPipe p)
        {
            var t = Load(p); bool old = info.Kind == 'Y'; Func<int, int, int> um = (s, k) => old ? s == 6 ? Math.Max(0, 39 - t[s][k]) * 100 : (t[s][k] + 1) * 100 : t[s][k] * info.Unit;
            var o = new MagState { Ids = ids, Tunes = ids.Select(k => new Tune { Act = um(0, k), Rel = um(1, k), Down = um(2, k), Up = um(3, k), Bottom = um(6, k), Rapid = (t[Kind][k] & 0x80) != 0 }).ToArray() };
            if (!old) foreach (int a in ids.OrderBy(x => x)) { int b = t[Mate][a]; if (a < b && Joined(t, a, b) && ids.Contains(b)) o.Pairs.Add(new Pair { A = a, B = b, Mode = 0 }); } return o;
        }
        static bool Joined(int[][] t, int a, int b) { return a != b && a < Slots && b < Slots && (t[Kind][a] & 127) == Snap7 && (t[Kind][b] & 127) == Snap7 && t[Mate][a] == b && t[Mate][b] == a; }
        class Step1 { public int Sub, Slot, Was, Now; }

        public override void Write(IBus bus, Device d, MagState want, MagState now)
        {
            if (info.Kind == 'Y') throw new Exception("Command not allowed");
            foreach (var x in want.Pairs) if (x.A > x.B) { int a = x.A; x.A = x.B; x.B = a; } // both keys are equal here and are read back in this order
            using (var p = bus.Open(d, true))
            {
                Same(p, info); var had = Load(p); var goal = had.Select(x => x == null ? null : (int[])x.Clone()).ToArray();
                for (int n = 0; n < ids.Length; n++)
                {
                    var v = want.Tunes[n]; var was = now.Tunes[n]; int k = ids[n]; Action<int, int, int> set = (s, x, y) => { if (x != y) goal[s][k] = x / info.Unit; };
                    set(0, v.Act, was.Act); set(1, v.Rel, was.Rel); set(2, v.Down, was.Down); set(3, v.Up, was.Up); set(6, v.Bottom, was.Bottom); if (v.Rapid != was.Rapid) goal[Kind][k] = goal[Kind][k] & 127 | (v.Rapid ? 128 : 0);
                }
                foreach (var x in now.Pairs.Where(x => !want.Pairs.Any(x.Same))) { if (!Joined(had, x.A, x.B)) throw Hall.Odd(); foreach (int k in new[] { x.A, x.B }) { goal[Kind][k] &= 128; goal[Mate][k] = 255; } }
                foreach (var x in want.Pairs.Where(x => !now.Pairs.Any(x.Same))) { if (((goal[Kind][x.A] | goal[Kind][x.B]) & 127) != 0) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다."); goal[Kind][x.A] |= Snap7; goal[Kind][x.B] |= Snap7; goal[Mate][x.A] = x.B; goal[Mate][x.B] = x.A; }
                var todo = new List<Step1>(); foreach (int s in Wide.Concat(new[] { Kind, Mate })) for (int k = 0; k < Slots; k++) if (had[s][k] != goal[s][k]) todo.Add(new Step1 { Sub = s, Slot = k, Was = had[s][k], Now = goal[s][k] }); if (todo.Count == 0) return;
                try { Put(p, todo, false); if (!Holds(p, goal)) throw new Exception("설정 적용 확인 실패"); }
                catch { try { todo.Reverse(); Put(p, todo, true); Holds(p, had); } catch { } throw; }
            }
        }
        /// <summary>One value per message. The last one carries the mark that stores them all for good.</summary>
        static void Put(IPipe p, List<Step1> todo, bool back)
        {
            for (int n = 0; n < todo.Count; n++) { var x = todo[n]; int v = back ? x.Was : x.Now; byte end = (byte)(n == todo.Count - 1 ? 1 : 0); if (Wide.Contains(x.Sub)) Send(p, 0x65, (byte)x.Sub, 0, (byte)x.Slot, end, 0, 0, 0, (byte)v, (byte)(v >> 8)); else Send(p, 0x65, (byte)x.Sub, 0, (byte)x.Slot, end, 0, 0, 0, (byte)v); Settle.For(12); }
            Settle.For(350);
        }
        /// <summary>Storing takes a moment, so the answer may be old at first.</summary>
        bool Holds(IPipe p, int[][] goal) { for (int i = 0; i < 6; i++) { try { Same(p, info); var t = Load(p); if (!t.Where((x, s) => x != null && !x.SequenceEqual(goal[s])).Any()) return true; } catch { } Settle.For(250); } return false; }

        // ---- keys ----
        /// <summary>Four bytes per key: kind, then up to three keys pressed together. The Fn layer is another table whose layout the sources disagree about, so it is left alone.</summary>
        class RongYuanMap : KeyMap
        {
            public Info info; const int Last = 125; // the keyboard does not check the number itself
            static int Code(byte[] m, int o)
            {
                if (m[o] == 10 && m[o + 1] == 1 && m[o + 2] == 0 && m[o + 3] == 0) return Codes.Fn; if (m[o] != 0) return Codes.Other;
                var k = new[] { m[o + 1], m[o + 2], m[o + 3] }.Where(x => x != 0).ToArray(); return k.Length == 0 ? 0 : k.Length == 1 && Codes.Basic(k[0]) ? k[0] : Codes.Other; // a single key may stand in any of the three places
            }
            /// <summary>A key with another job (several strokes, tap and hold, toggle, SOCD) uses its entry in its own way.</summary>
            static int Code(byte[] m, int o, int job) { return (job & 127) != 0 ? Codes.Other : Code(m, o); }
            static byte[] Part(IPipe p, int at, int n) { return Page(p, 0x8A, (byte)at, 0xFF, (byte)n, 0); }
            static byte[] Table(IPipe p, int at) { return Enumerable.Range(0, 8).SelectMany(n => Part(p, at, n)).ToArray(); }
            static byte[] Jobs(IPipe p, int n) { return Page(p, 0xE5, Kind, 1, (byte)n); }
            public override int[] Read(IBus bus, Device d, int layer, int cols)
            {
                using (var p = bus.Open(d, true)) { Same(p, info); var m = Table(p, Profile(p)); var j = Jobs(p, 0).Concat(Jobs(p, 1)).ToArray(); return Enumerable.Range(0, Slots).Select(k => Code(m, k * 4, j[k])).ToArray(); }
            }
            public override int Get(IBus bus, Device d, int layer, int slot)
            {
                if (layer != 0 || slot < 0 || slot >= Slots) throw new Exception("Invalid key"); using (var p = bus.Open(d, true)) { Same(p, info); return Code(Part(p, Profile(p), slot / 16), slot % 16 * 4, Jobs(p, slot / 64)[slot % 64]); }
            }
            protected override void Put(IBus bus, Device d, int layer, int slot, int code)
            {
                if (layer != 0 || slot < 0 || slot > Last) throw new Exception("Invalid key");
                using (var p = bus.Open(d, true))
                {
                    Same(p, info); int at = Profile(p), o = slot * 4; var had = Table(p, at); int was = Code(had, o, Jobs(p, slot / 64)[slot % 64]); if (!Codes.Basic(was)) throw new Exception("다른 기능이 지정된 키는 바꾸지 않습니다."); if (was == code) return;
                    try { Enter(p, at, slot, 0, 0, (byte)code, 0); if (!Holds(p, at, slot, had, code)) throw new Exception("설정 적용 확인 실패"); }
                    catch { try { Enter(p, at, slot, had[o], had[o + 1], had[o + 2], had[o + 3]); Holds(p, at, slot, had, was); } catch { } throw; }
                }
            }
            /// <summary>Profile, key, length, "store for good", layer, then the entry. The maker's page leaves the length empty; the tests on the confirmed board filled it in.</summary>
            void Enter(IPipe p, int at, int slot, byte a, byte b, byte c, byte e) { Send(p, 0x0A, (byte)at, (byte)slot, 0, (byte)(info.Id == 2704 ? 4 : 0), 1, 0, 0, a, b, c, e); Settle.For(350); }
            /// <summary>The key has its new job and every other entry is as before. The answer may be old at first.</summary>
            bool Holds(IPipe p, int at, int slot, byte[] had, int code)
            {
                for (int i = 0; i < 6; i++) { try { Same(p, info); var m = Table(p, at); if (Code(m, slot * 4) == code && !m.Where((x, n) => n / 4 != slot && x != had[n]).Any()) return true; } catch { } Settle.For(250); } return false;
            }
        }

        // ---- lighting ----
        class Glow : Zone
        {
            readonly Info info;
            public Glow(Info i) { info = i; Effects = "꺼짐|단색|숨쉬기|네온|파도|Ripple|Raindrops|Snake|Press Action|Converge|Sine Wave|Kaleidoscope|Line Wave|레이저|Circle Wave|Dazzling|Rain Down|Meteor|Press Action Off|Train|Fireworks".Split('|'); Values = Enumerable.Range(0, 13).Concat(new[] { 14, 15, 16, 17, 18, 19, 23, 24 }).ToArray(); MaxBright = 4; MaxSpeed = i.Slow; HasMany = true; } // pictures, music and screen colours need the maker's software
            public Light From(byte[] r)
            {
                bool white = r[5] == 250 && r[6] == 250 && r[7] == 242; int h, s; if (white) h = s = 0; else Tint.Split(r[5], r[6], r[7], out h, out s); // white is stored slightly warm
                return new Light { Effect = r[1], Speed = Math.Max(0, info.Slow - r[2]), Bright = Math.Min((int)r[3], MaxBright), Many = (r[4] & 15) == info.Many, Hue = h, Sat = s };
            }
            public override Light Read(IBus bus, Device d) { using (var p = bus.Open(d, true)) { Same(p, info); return From(Ask(p, 0x87)); } }
            public override void Write(IBus bus, Device d, Light w, Light now)
            {
                using (var p = bus.Open(d, true))
                {
                    Same(p, info); var had = Ask(p, 0x87).Take(8).ToArray(); had[0] = 7; var g = (byte[])had.Clone(); int own = info.Many == 7 ? 8 : 7; bool tint = w.Hue != now.Hue || w.Sat != now.Sat;
                    if (w.Effect != now.Effect) { g[1] = (byte)w.Effect; g[4] = (byte)(w.Many ? info.Many : Array.IndexOf(Values, now.Effect) < 0 || (g[4] & 15) == info.Many ? own : g[4] & 15); } // directions differ per effect: start with the first
                    if (w.Speed != now.Speed) g[2] = (byte)(info.Slow - w.Speed); if (w.Bright != now.Bright) g[3] = (byte)w.Bright;
                    if (tint) { var c = w.Sat == 0 ? new byte[] { 250, 250, 242 } : Tint.Mix(w.Hue, w.Sat); Array.Copy(c, 0, g, 5, 3); } if (w.Many != now.Many || tint && !w.Many) g[4] = (byte)(g[4] & 0xF0 | (w.Many ? info.Many : own));
                    if (g.SequenceEqual(had)) return; try { Send(p, g); if (!Holds(p, g)) throw new Exception("설정 적용 확인 실패"); } catch { try { Send(p, had); Holds(p, had); } catch { } throw; }
                }
            }
            static bool Holds(IPipe p, byte[] g) { for (int i = 0; i < 12; i++) { Settle.For(200); try { var r = Ask(p, 0x87); if (r.Skip(1).Take(7).SequenceEqual(g.Skip(1))) return true; } catch { } } return false; }
        }
    }

    /// <summary>A simulated RongYuan keyboard for tests and demos, written from the published byte layout.</summary>
    public class SimRongYuanKeys : IFake
    {
        public int Id, Version = 0x509, Radio, Precision = -1, Pid = 0x5030, Vid = 0x3151, Lag, RefuseAt = -1, IgnoreAt = -1, Writes, Commits; public byte Profile, Rate = 3; public bool Broken, Deaf;
        public byte[] Light = { 4, 1, 3, 0x17, 255, 0, 0 }; public readonly byte[][] Maps = Enumerable.Range(0, 16).Select(x => new byte[512]).ToArray(); public int KeyRefuseAt = -1, KeyIgnoreAt = -1, KeySpoilAt = -1, KeyWrites; public bool Front, Blind; // profile * 4 + layer; Front: a changed key comes back in the first place; Blind: the key table cannot be read
        public byte[] Map { get { return Maps[Profile * 4]; } } public Dictionary<int, byte[]> Tab = new Dictionary<int, byte[]>(); public List<string> Log = new List<string>();
        // 75 % board, columns of six
        const string Board75 = "29352B39E1E03A1E140400E33B1F1A161DE23C2008071B003D21150906003E22170A19003F231C0B052C4024180D110041250C0E10004226120F36E6432713333700442D2F3438E4452E3000E5504C2A3128525100 4A4B4E4D4F";
        public SimRongYuanKeys() : this(2949) { Version = 0x408; Fill(200); }
        public SimRongYuanKeys(int id)
        {
            Id = id; var h = Board75.Replace(" ", ""); for (int i = 0; i < h.Length / 2; i++) Map[i * 4 + 2] = Convert.ToByte(h.Substring(i * 2, 2), 16); Map[65 * 4] = 10; Map[65 * 4 + 1] = 1; new byte[] { 3, 0, 0xE9, 0 }.CopyTo(Map, 90 * 4); new byte[] { 3, 0, 0xEA, 0 }.CopyTo(Map, 91 * 4); Fill(400);
            for (int i = 1; i < 16; i++) if (i % 4 == 0) Map.CopyTo(Maps[i], 0); else for (int k = 0; k < 512; k++) Maps[i][k] = (byte)(i * 16 + k % 4); // other profiles start the same, other layers hold something recognisable
        }
        /// The British board: an extra key beside the left Shift, # beside a tall Enter.
        public SimRongYuanKeys Iso() { for (int i = 0; i < 16; i += 4) { Maps[i][10 * 4 + 2] = 100; Maps[i][17 * 4 + 2] = 0xE3; Maps[i][11 * 4 + 2] = 0; Maps[i][23 * 4 + 2] = 0xE2; Maps[i][75 * 4 + 2] = 0x32; Maps[i][80 * 4 + 2] = 0; } return this; }
        /// Every key: press at "act" counts, release the same, rapid trigger 1/4 of it.
        public void Fill(int act) { foreach (int s in new[] { 0, 1, 2, 3, 6 }) { Tab[s] = new byte[256]; int v = s < 2 ? act : s == 6 ? 0 : act / 4; for (int i = 0; i < 128; i++) { Tab[s][i * 2] = (byte)v; Tab[s][i * 2 + 1] = (byte)(v >> 8); } } Tab[7] = new byte[128]; Tab[9] = Enumerable.Repeat((byte)255, 128).ToArray(); }
        public Device Device { get { return new Device { Path = "sim-rongyuan", Name = "USB Gaming Keyboard", Vendor = Vid, Product = Pid, Page = 0xFFFF, Usage = 2, Feature = 65 }; } }
        public IPipe Open() { return new P { s = this }; }
        class P : IPipe
        {
            public SimRongYuanKeys s; byte[] last = new byte[64]; readonly Queue<byte[]> late = new Queue<byte[]>(); public void Dispose() { } public void Write(byte[] b) { throw new Exception("no output reports"); } public byte[] Read(int n) { throw new Exception("HID timeout"); } public byte[] Read(int n, int ms) { throw new Exception("HID timeout"); }
            public bool GetFeature(byte[] b) { if (s.Deaf || b.Length != 65 || b[0] != 0) return false; Array.Copy(late.Count > s.Lag ? late.Dequeue() : last, 0, b, 1, 64); return true; }
            void Answer(byte[] r) { var x = new byte[64]; Array.Copy(r, x, Math.Min(64, r.Length)); if (s.Lag > 0) late.Enqueue(x); else last = x; }
            public bool SetFeature(byte[] b)
            {
                if (b.Length != 65 || b[0] != 0) return false; var m = b.Skip(1).ToArray(); s.Log.Add(BitConverter.ToString(m, 0, 11)); int at = m[0] == 7 ? 8 : 7; if ((m.Take(at).Sum(x => x) + m[at] & 255) != 255) return false; bool old = s.Precision == -2;
                switch (m[0])
                {
                    case 0x8F: Answer(new byte[] { 0x8F, (byte)s.Id, (byte)(s.Id >> 8), 0, 0, 0, 0, (byte)s.Version, (byte)(s.Version >> 8) }); return true;
                    case 0x80: Answer(new byte[] { 0x80, (byte)s.Radio, (byte)(s.Radio >> 8) }); return true;
                    case 0x83: Answer(new byte[] { 0x83, 0, s.Rate }); return true;
                    case 0x84: Answer(new byte[] { 0x84, s.Profile }); return true;
                    case 0x85: Answer(new byte[] { 0x85, (byte)(s.Profile * 4) }); return true;
                    case 0x87: Answer(new byte[] { 0x87 }.Concat(s.Light).ToArray()); return true;
                    case 0xE6: Answer(s.Precision < 0 ? new byte[] { 0xE6 } : new byte[] { 0xE6, 0xAA, (byte)s.Precision }); return true;
                    case 0x8A: if (s.Blind || m[1] != s.Profile || m[2] != 255 || m[3] > 7 || m[4] != 0) return false; Answer(s.Map.Skip(m[3] * 64).Take(64).ToArray()); return true;
                    case 0x89: if (!old || m[1] != s.Profile * 4 || m[2] > 7) return false; Answer(s.Map.Skip(m[2] * 64).Take(64).ToArray()); return true;
                    case 0xE5: if (m[2] != 1 || !s.Tab.ContainsKey(m[1]) || m[3] * 64 >= s.Tab[m[1]].Length) return false; Answer(s.Tab[m[1]].Skip(m[3] * 64).Take(64).ToArray()); return true;
                    case 0x03: if (m[2] > 6) return false; if (!s.Broken) s.Rate = m[2]; return true;
                    case 0x07: if (!s.Broken) s.Light = m.Skip(1).Take(7).ToArray(); return true;
                    case 0x0A:
                        if (old || m[1] != s.Profile || m[2] > 125 || m[3] != 0 || m[4] != (s.Id == 2704 ? 4 : 0) || m[5] != 1 || m[6] > 3 || m.Skip(12).Any(x => x != 0)) return false; int w = s.KeyWrites++; if (w == s.KeyRefuseAt) return false; if (w == s.KeyIgnoreAt) return true;
                        var e = m.Skip(8).Take(4).ToArray(); if (s.Front && e[0] == 0 && e[1] == 0) { e[1] = e[2]; e[2] = 0; } if (w == s.KeySpoilAt) e[2] ^= 1; e.CopyTo(s.Maps[m[1] * 4 + m[6]], m[2] * 4); return true;
                    case 0x65:
                        if (old || m[2] != 0 || m[3] > 127 || m[4] > 1 || !s.Tab.ContainsKey(m[1])) return false; int n = s.Writes++; if (n == s.RefuseAt) return false; if (m[4] == 1) s.Commits++; if (n == s.IgnoreAt || s.Broken) return true;
                        if (s.Tab[m[1]].Length == 256) Array.Copy(m, 8, s.Tab[m[1]], m[3] * 2, 2); else s.Tab[m[1]][m[3]] = m[8]; return true;
                }
                return false; // unknown command
            }
        }
    }
}
