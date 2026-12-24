using System;
using System.Collections.Generic;
using System.Linq;

namespace Hayen
{
    /// <summary>One way of talking to a maker's magnetic keyboards. Owns decides from the USB numbers and the interface shape alone; nothing is sent to anything it does not own.</summary>
    public class Hall
    {
        /// <summary>The maker's own settings page, offered whenever Hayen cannot do something itself.</summary>
        public string Url; public Func<Device, bool> Owns;
        /// <summary>The settings sit on an interface Windows keeps to itself, which opens without read and write rights. Feature reports still work.</summary>
        public Func<Device, bool> Shared = d => false;
        /// <summary>Asks who it is and draws it. Throws Elsewhere for a model that is recognised but cannot be set here.</summary>
        public Func<IBus, Device, Definition> Layout;
        /// <summary>Reads limits, switches, lighting and polling rate. Only reading commands may be sent.</summary>
        public Func<IBus, Device, Definition, Board> Board;

        public static List<Hall> All { get { return Found.List; } }
        static class Found
        {
            public static readonly List<Hall> List = new List<Hall>();
            static Found() { foreach (var t in typeof(Hall).Assembly.GetTypes().Where(t => t.Name.EndsWith("Halls")).OrderBy(t => t.Name, StringComparer.Ordinal)) List.AddRange((Hall[])t.GetField("List").GetValue(null)); } // every class in src\halls named SomethingHalls with a public List
        }
        public static Hall Of(Device d) { return All.FirstOrDefault(m => m.Owns(d)); }

        /// <summary>Known, but its settings can only be changed on the maker's page. Url: null for the driver's page, "" when not even the maker is certain.</summary>
        public class Elsewhere : Exception { public readonly string Name, Url; public Elsewhere(string name, string url = null) : base("Not supported") { Name = name; Url = url; } }
        /// <summary>Reads input reports until one belongs to the request. Others, such as key notices, are skipped.</summary>
        public static byte[] Wait(IPipe p, int size, int ms, Func<byte[], bool> mine)
        {
            var until = DateTime.UtcNow.AddMilliseconds(ms);
            for (int i = 0; i < 400; i++) { int left = (int)(until - DateTime.UtcNow).TotalMilliseconds; if (left <= 0) break; byte[] r; try { r = p.Read(size, left); } catch { break; } if (mine(r)) return r; }
            throw new Exception("키보드 응답 없음");
        }
        /// <summary>The keyboard answered, but not as this driver expects.</summary>
        public static Exception Odd() { return new Exception("키보드 정보 응답 미확인"); }
    }
}
