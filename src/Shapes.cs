using System;
using System.Text.RegularExpressions;

namespace Hayen
{
    /// <summary>What a device is built like, going by its name. Only for its picture: nothing sent to a device depends on it. A model that is not listed gets the usual picture, so only builds that are known belong here.</summary>
    public static class Shapes
    {
        /// <summary>Ergo: shaped for the right hand. Small: held with the fingertips. Holes: openings in the top or the sides, not just underneath. Frame: large openings between struts, as on WLmouse shells, in place of small six-sided ones.</summary>
        [Flags] public enum Build { Plain = 0, Ergo = 1, Small = 2, Holes = 4, Frame = 8 }
        // the first line that fits decides, so exceptions stand before their family
        static readonly object[,] Known =
        {
            { "Beast Miao", 14 }, { "Beast G", 0 }, { "WLmouse (Beast|Strider)", 12 }, { "Sword X", 1 },
            { "Fenrir", 7 }, { "HSK Pro 4K", 6 }, { "HSK", 2 }, { "HTS Plus(?! Pro)", 4 },
            { "Finalmouse", 4 }, { "StormBreaker", 5 }, { "Trinity CF", 4 }, { "ATK (Ghost|Phantom)", 4 }, { "ATK (Z1|Y9)", 1 }, { "Akitsu", 4 }, { "Attack Shark (R2|R3|R5 Ultra)$", 4 }, { "GravaStar", 4 }, { "Angry Miao", 4 },
            { "Glorious Model (D|I)", 5 }, { "Glorious Model O", 4 }, { "Pulsefire Haste(?! 2)", 4 }, { "MM711", 4 }, { "M808", 5 }, { "Aerox [59]", 5 }, { "Aerox", 4 }, { "Viper Mini Signature", 4 },
            { "Zaunkoenig", 2 }, { "X2F", 2 }, { "AIR28", 3 }, { "Darmoshark (M3 Micro|M5 Air)", 2 },
            { "Left-Handed", 0 }, { "Razer (DeathAdder|Basilisk|Naga|Mamba|Imperator|Pro Click)", 1 }, { "SteelSeries (Prime|Rival (5|300|310|500|600|650|700|710))\\b", 1 }, { "Logitech .*(G(402|403|502|603|604|700|703)|MX Master|DEX)", 1 },
            { "Xlite|ZywOo|JV-X", 1 }, { "Incott (Ghero|G24)", 1 }, { "LAMZU (Thorn|Paro)", 1 }, { "MCHOSE V7", 1 }, { "ER21", 1 }, { "Keychron M7", 1 }, { "Terra Pro", 1 }, { "Zaopin Z2", 1 }, { "Predator|M612|M908|M901", 1 },
            { "Nightsword|Ironclaw|Scimitar|Kone|IntelliMouse|Gladius|TUF Gaming M3|Venus MMO|VAXEE .*Ergo", 1 }
        };
        public static Build Of(string name) { for (int i = 0; i < Known.GetLength(0); i++) if (Regex.IsMatch(name ?? "", (string)Known[i, 0], RegexOptions.IgnoreCase)) return (Build)Known[i, 1]; return Build.Plain; }
        /// <summary>How many keys a keyboard has going by its name, as one of the usual sizes: 61, 68, 82, 87, 98 or 104. 87 when the name does not say.</summary>
        public static int Size(string name)
        {
            foreach (Match m in Regex.Matches(name ?? "", @"(?<!\d)\d{2,3}(?!\d)")) { int n = int.Parse(m.Value); if (n >= 60 && n <= 64) return 61; if (n >= 65 && n <= 68) return 68; if (n == 80 || n == 87) return 87; if (n >= 75 && n <= 84) return 82; if (n >= 96 && n <= 100) return 98; if (n >= 104 && n <= 108) return 104; }
            return Regex.IsMatch(name ?? "", @"\bmini\b", RegexOptions.IgnoreCase) ? 61 : 87;
        }
    }
}
