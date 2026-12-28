using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Hayen
{
    /// <summary>
    /// Makers whose devices Hayen recognises but does not control. It sends them nothing and opens the official page instead.
    /// Own = uses the VIA channel for a different protocol, so it must not be treated as a VIA keyboard.
    /// </summary>
    public class Brand
    {
        public string Name, Url; public int Vendor; public bool Own; Regex match;
        static Brand B(string name, int vendor, string match, string url, bool own = false) { return new Brand { Name = name, Vendor = vendor, match = new Regex(match, RegexOptions.IgnoreCase), Url = url, Own = own }; }
        public static readonly List<Brand> All = new List<Brand>
        {
            B("Geonworks", 0, @"venom.?60", "https://venom.how/", true), B("ATK", 0x373B, @"^(ATK|VXE|VGN)\b", "https://hub.atk.pro/", true),
            B("Razer", 0x1532, @"^razer\b", "https://www.razer.com/synapse-4"), B("Logitech", 0x046D, @"^logitech\b", "https://www.logitechg.com/en-us/software/ghub"), B("SteelSeries", 0x1038, @"^steelseries\b", "https://steelseries.com/gg"),
            B("Corsair", 0x1B1C, @"^corsair\b", "https://www.corsair.com/us/en/s/icue"), B("Wooting", 0x31E3, @"^wooting\b", "https://wootility.io/"), B("HyperX", 0, @"hyperx", "https://hyperx.com/pages/ngenuity"),
            B("ASUS ROG", 0, @"^(asus )?(rog|tuf)\b", "https://rog.asus.com/"), B("Finalmouse", 0x361D, @"finalmouse", "https://xpanel.finalmouse.com/"), B("Pulsar", 0x3710, @"^pulsar\b", "https://www.pulsar.gg/"), B("LAMZU", 0, @"lamzu", "https://www.lamzu.net/"),
            B("Endgame Gear", 0x3367, @"endgame ?gear", "https://www.endgamegear.com/"), B("G-Wolves", 0, @"g-?wolves", "https://www.g-wolves.com/"), B("Ninjutso", 0, @"ninjutso", "https://ninjutso.com/pages/download"), B("ZOWIE", 0, @"zowie", "https://zowie.benq.com/"), B("VAXEE", 0, @"vaxee", "https://vaxee.co/"),
            B("Glorious", 0, @"^(glorious|gmmk)\b", "https://www.gloriousgaming.com/"), B("Keychron", 0x3434, @"^keychron\b", "https://launcher.keychron.com/"), B("NuPhy", 0, @"^nuphy\b", "https://nuphy.io/"), B("DrunkDeer", 0, @"drunkdeer", "https://drunkdeer-antler.com/"),
            B("Gateron", 0, @"gateron|^gt60\b", "https://www.gateron.com/"), B("MCHOSE", 0, @"mchose", "https://mchose.com/"), B("Wallhack", 0x3879, @"^wallhack\b", "https://terminal.wallhack.com/"), B("AULA", 0, @"^aula\b", "https://www.aulastar.com/"), B("Redragon", 0, @"^redragon\b", "https://redragonshop.com/"), B("Epomaker", 0, @"^epomaker\b", "https://epomaker.com/"), B("DURGOD", 0, @"^durgod\b", "https://www.durgod.com/"), B("Arbiter Studio", 0, @"^arbiter\b", "https://app.arbiterstudio.com/"),
            B("Everglide", 0, @"^everglide\b", "https://www.everglide.com/"), B("darkFlash", 0, @"^darkflash\b", "https://www.darkflash.com/"), B("Wuque Studio", 0, @"^wuque\b", "https://shop.wuquestudio.com/"), B("MelGeek", 0, @"^melgeek\b", "https://www.melgeek.com/"), B("Royal Kludge", 0, @"^(royal ?kludge|rk)\b", "https://rkgamingstore.com/"), B("YUNZII", 0, @"^yunzii\b", "https://www.yunzii.com/"), B("Womier", 0, @"^womier\b", "https://womierkeyboard.com/"), B("Lofree", 0, @"^lofree\b", "https://www.lofree.co/"),
            B("Attack Shark", 0, @"attack ?shark", "https://attackshark.com/"), B("Akko", 0, @"^(akko|monsgeek)\b", "https://en.akkogear.com/"), B("Ducky", 0, @"^ducky\b", "https://ducky.global/"), B("Cooler Master", 0x2516, @"cooler ?master", "https://www.coolermaster.com/"),
        };
        public static Brand Of(Device d) { return All.FirstOrDefault(b => b.match.IsMatch(d.Name)) ?? All.FirstOrDefault(b => b.Vendor != 0 && b.Vendor == d.Vendor); }
    }
    /// <summary>One connected product, as shown on the home page.</summary>
    public class Item
    {
        public int Id; public string Name, Url; public bool Keyboard, Ready, Asleep, View, Gone; public Device Dev; public Definition Def; public Msg Status = ""; public Power Power;
        /// <summary>What stays on screen for a moment after the device was unplugged.</summary>
        public Item Left() { var x = (Item)MemberwiseClone(); x.Ready = x.View = false; x.Gone = true; x.Url = null; x.Power = null; x.Status = "연결 해제"; return x; }
        public string Key { get { return Id.ToString("X8"); } }
        /// <summary>Everything pointing or typing that Hayen has no controls for: known brands get a link, the rest are listed by name.</summary>
        public static Item Other(IEnumerable<Device> group)
        {
            var g = group.ToList(); bool mouse = g.Any(x => x.Page == 1 && x.Usage == 2), keys = g.Any(x => x.Page == 1 && x.Usage == 6), via = g.Any(x => x.IsVia); var d = g.FirstOrDefault(x => Brand.Of(x) != null) ?? g[0]; var b = Brand.Of(d);
            if (!mouse && !keys && !via && !g.Any(x => x.IsKeyboard) && (b == null || !b.Own)) return null; // headsets, webcams, hubs
            string n = d.Name.Trim(); bool plain = n == "" || n == "HID Device" || Regex.IsMatch(n, @"^(usb|gaming|2\.4g|wireless|8k)?\s*(wireless\s*)?(receiver|dongle|device)$", RegexOptions.IgnoreCase);
            bool named = Regex.IsMatch(n, @"venom|edge\d|\brs\d|hex\d|keyboard|yogo|huntsman|blackwidow|apex|\bk\d+\b|60|68|75|80|87|98", RegexOptions.IgnoreCase), says = Regex.IsMatch(n, @"mouse|mice", RegexOptions.IgnoreCase); bool kb = !says && (via || named || keys && !mouse); // gaming mice also expose a keyboard interface
            string name = b == null ? plain ? L.T(kb ? "USB 키보드" : "USB 마우스") : n : plain ? b.Name : n.IndexOf(b.Name, System.StringComparison.OrdinalIgnoreCase) >= 0 ? n : b.Name + " " + n;
            return new Item { Id = d.Id, Name = name, Url = b == null ? null : b.Url, Keyboard = kb, Dev = d, Status = b == null ? "연결됨 · Hayen에서 설정할 수 없는 모델" : "감지됨 · 공식 웹에서 설정" };
        }
    }
}
