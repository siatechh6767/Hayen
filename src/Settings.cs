using System;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows.Media;
using Microsoft.Win32;

namespace Hayen
{
    public class Settings
    {
        public int Mode = 0, Language = 0, Blur = 1; // Mode: dark, light, system. Language: system, then L.Ids in order. Blur is the backdrop: plain, soft, waves.
        public bool Calm = false, AutoScan = true, Online = true, Tray = false; // Tray: closing the window leaves Hayen running next to the clock
        public static Settings Now = new Settings(); static string file;
        public static void Load(string dir)
        {
            file = Path.Combine(dir, "settings.json"); Settings s = null; try { s = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(file)); } catch { }
            Now = s ?? new Settings(); Now.Mode = Fit(Now.Mode, 0); Now.Language = Now.Language < 0 || Now.Language > L.Ids.Length ? 0 : Now.Language; Now.Blur = Fit(Now.Blur, 1); Apply();
        }
        static int Fit(int v, int d) { return v < 0 || v > 2 ? d : v; }
        public static bool Save() { try { File.WriteAllText(file, new JavaScriptSerializer().Serialize(Now)); return true; } catch { return false; } }
        public static void Apply()
        {
            string sys = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName; L.Now = Now.Language == 0 ? sys : L.Ids[Now.Language - 1];
            Theme.Light = Now.Mode == 1 || Now.Mode == 2 && SystemLight();
        }
        static bool SystemLight() { try { return Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1)) == 1; } catch { return true; } }
    }

    /// <summary>Two black-and-white themes: ink on glass, and one solid for the selected thing.</summary>
    public static class Theme
    {
        public static bool Light;
        public static Color Ink(double a) { byte v = (byte)(Light ? 14 : 255); return Color.FromArgb((byte)Math.Round(a * 255), v, v, v); }
        public static Color Solid { get { return Light ? Color.FromRgb(20, 20, 22) : Color.FromRgb(244, 244, 246); } }
        public static Color SolidHover { get { return Light ? Color.FromRgb(52, 52, 56) : Colors.White; } }
        public static Color OnSolid { get { return Light ? Color.FromRgb(250, 250, 251) : Color.FromRgb(10, 10, 11); } }
        public static Color Base { get { return Light ? Color.FromRgb(236, 236, 238) : Colors.Black; } }
        /// <summary>The one colour in the app: a battery that is being charged. Darker on light glass, to stay readable.</summary>
        public static Color Charge { get { return Light ? Color.FromRgb(22, 128, 58) : Color.FromRgb(48, 209, 88); } }
    }
}
