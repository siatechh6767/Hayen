using System;
using System.Collections.Generic;

namespace Hayen
{
    /// <summary>
    /// DURGOD K100 magnetic: recognised only, nothing is ever sent. The one published command cannot be used responsibly: the keyboard has no known way to say who it is,
    /// to report its values or to confirm a change, other boards share its USB number, and a neighbouring command erased the firmware of the author's own keyboard.
    /// </summary>
    public static class DurgodHalls
    {
        public static readonly Hall[] List = { new Hall { Url = "https://www.durgod.com/", Owns = d => d.Vendor == 0x0416 && d.Product == 0x7372 && d.Page == 0xFF1B && d.Output >= 64 && d.Output <= 65 && (Named(d) || d.Usage != 0x91 || d.Input != 64 || d.Output != 64), Layout = (b, d) => { throw new Hall.Elsewhere(Named(d) ? "DURGOD K100" : null); }, Board = (b, d, f) => { throw new Hall.Elsewhere(null); } } };
        public static bool Named(Device d) { return d.Name.IndexOf("K100", StringComparison.OrdinalIgnoreCase) >= 0 || d.Name.IndexOf("durgod", StringComparison.OrdinalIgnoreCase) >= 0; } // otherwise the name it reports over USB is shown, and what looks like a Redragon K721 goes to that driver
    }

    /// <summary>Simulated K100. It only counts what it receives.</summary>
    public class SimDurgodKeys : IFake
    {
        public string Name = "DURGOD K100"; public int Opened; public List<string> Log = new List<string>();
        public Device Device { get { return new Device { Path = "sim-durgod", Name = Name, Vendor = 0x0416, Product = 0x7372, Page = 0xFF1B, Usage = 1, Input = 64, Output = 64 }; } }
        public IPipe Open() { Opened++; return new P { s = this }; }
        class P : IPipe
        {
            public SimDurgodKeys s; public void Dispose() { } public bool SetFeature(byte[] b) { s.Log.Add("feature"); return false; } public bool GetFeature(byte[] b) { return false; }
            public byte[] Read(int n) { return Read(n, 900); } public byte[] Read(int n, int ms) { throw new Exception("HID timeout"); } public void Write(byte[] m) { s.Log.Add(BitConverter.ToString(m)); }
        }
    }
}
