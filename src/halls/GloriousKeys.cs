using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>
    /// Glorious GMMK 3 HE and GMMK 3 Pro HE with their original firmware: recognised by number, settings on the maker's page. Nothing is ever sent.
    /// The keyboard reports neither its values nor its profile in use. The one known way to set the switches (1. choose profile and layer, 2. switch to "custom", 3. one value for the whole profile layer)
    /// would move the owner to a profile and layer Hayen has to guess, and with it the keymap and lighting in use. It also cannot set single keys. No part of it was tried on hardware.
    /// </summary>
    public static class GloriousKeysHalls
    {
        public const string Url = "https://www.gloriousgaming.com/pages/software";
        // size: 342D number, then the two 3794 numbers, ANSI and ISO
        static readonly Dictionary<int, string> Names = Table(
            "HE 100%:E3DF,B31B,B308:E3F4,B33B,B328", "HE 75%:E3DE,B31A,B307:E3F3,B33A,B327", "HE 65%:E3DD,B319,B306:E3F2,B339,B326",
            "Pro HE 100%:E3DC,B312,B302:E3F1,B332,B322", "Pro HE 75%:E3DB,B311,B301:E3F0,B331,B321", "Pro HE 65%:E3DA,B310,B300:E3EF,B330,B320",
            "Pro HE Wireless 100%:E3D9,B317,B305:E3EE,B337,B325", "Pro HE Wireless 75%:E3D8,B315,B304:E3ED,B335,B324", "Pro HE Wireless 65%:E3D7,B313,B303:E3EC,B333,B323");
        static Dictionary<int, string> Table(params string[] rows)
        {
            var t = new Dictionary<int, string>(); foreach (var r in rows) { var p = r.Split(':'); for (int i = 1; i < 3; i++) foreach (var x in p[i].Split(',')) { int id = Convert.ToInt32(x, 16); t[(id >= 0xE000 ? 0x342D : 0x3794) << 16 | id] = "Glorious GMMK 3 " + p[0] + (i == 2 ? " (ISO)" : ""); } } return t;
        }
        public static string Named(Device d) { string s; return Names.TryGetValue(d.Id, out s) ? s : null; }
        public static readonly Hall[] List = { new Hall { Url = Url, Owns = d => Named(d) != null && d.Page == 0xFFFF && d.Usage == 2 && d.Feature >= 64, Layout = (b, d) => { throw new Hall.Elsewhere(Named(d)); }, Board = (b, d, f) => { throw new Hall.Elsewhere(Named(d)); } } };
    }

    /// <summary>A GMMK 3 HE that notes every attempt to talk to it.</summary>
    public class SimGloriousKeys : IFake
    {
        readonly int vendor, product; public int Touched;
        public SimGloriousKeys() : this(0xE3DB) { } public SimGloriousKeys(int product) { this.product = product; vendor = product >= 0xE000 ? 0x342D : 0x3794; }
        public Device Device { get { return new Device { Path = "sim-glorious-keys", Name = "GMMK 3", Vendor = vendor, Product = product, Page = 0xFFFF, Usage = 2, Feature = 65, FeatureIds = new[] { 0 } }; } }
        public IPipe Open() { Touched++; return new P { s = this }; }
        class P : IPipe
        {
            public SimGloriousKeys s; public void Dispose() { } public void Write(byte[] b) { s.Touched++; } public bool SetFeature(byte[] b) { s.Touched++; return true; } public bool GetFeature(byte[] b) { s.Touched++; return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { throw new Exception("HID timeout"); }
        }
    }
}
