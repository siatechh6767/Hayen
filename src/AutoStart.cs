using System;
using System.IO;
using Microsoft.Win32;

namespace Hayen
{
    /// <summary>Starting with Windows. Windows' own list for the signed-in user is the only record, so what is shown is always what will happen. Needs no administrator.</summary>
    public static class AutoStart
    {
        const string Name = "Hayen"; public const string Quiet = "--quiet";
        public static string Root = @"Software\Microsoft\Windows\CurrentVersion", Exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
        /// <summary>For the demo: remembers the choice and leaves Windows alone.</summary>
        public static bool Pretend; static bool pretended;
        static string Run { get { return Root + @"\Run"; } } static string Allowed { get { return Root + @"\Explorer\StartupApproved\Run"; } }

        static string Entry() { using (var k = Registry.CurrentUser.OpenSubKey(Run)) return k == null ? null : k.GetValue(Name) as string; }
        static string FileOf(string entry) { if (entry == null || !entry.StartsWith("\"")) return null; int e = entry.IndexOf('"', 1); return e < 0 ? null : entry.Substring(1, e - 1); }
        /// <summary>Switched off in Task Manager or Windows Settings: the entry stays, marked with an odd first byte.</summary>
        static bool Barred() { using (var k = Registry.CurrentUser.OpenSubKey(Allowed)) { var b = k == null ? null : k.GetValue(Name) as byte[]; return b != null && b.Length > 0 && (b[0] & 1) == 1; } }
        static bool Mine(string entry) { return string.Equals(FileOf(entry), Exe, StringComparison.OrdinalIgnoreCase); }

        public static bool On { get { if (Pretend) return pretended; try { return Mine(Entry()) && !Barred(); } catch (Exception) { return false; } } }
        /// <summary>False when Windows did not take the change.</summary>
        public static bool Set(bool on)
        {
            if (Pretend) { pretended = on; return true; }
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Run)) if (on) k.SetValue(Name, "\"" + Exe + "\" " + Quiet); else k.DeleteValue(Name, false);
                using (var k = Registry.CurrentUser.OpenSubKey(Allowed, true)) if (k != null) k.DeleteValue(Name, false); // an old "off" mark would win over the user's new choice
                return On == on;
            }
            catch (Exception) { return false; }
        }
        /// <summary>After the program was moved: the entry follows it, unless the file it names is still there. An "off" mark is kept.</summary>
        public static void Mend()
        {
            if (Pretend) return;
            try { var e = Entry(); if (e == null || Mine(e)) return; var f = FileOf(e); if (f != null && !File.Exists(f)) using (var k = Registry.CurrentUser.OpenSubKey(Run, true)) k.SetValue(Name, "\"" + Exe + "\" " + Quiet); } catch (Exception) { }
        }
    }
}
