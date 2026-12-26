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
        public int Mode = 0, Language = 0, Blur = 1, Dark = 0, Light = 0; // Mode: dark, light, system. Language: system, then L.Ids in order. Blur is the backdrop: plain, soft, waves. Dark and Light: the look used in each mode, an index into Skin.Dark and Skin.Light.
        public bool Calm = false, AutoScan = true, Online = true, Tray = false; // Tray: closing the window leaves Hayen running next to the clock
        public static Settings Now = new Settings(); static string file;
        public static void Load(string dir)
        {
            file = Path.Combine(dir, "settings.json"); Settings s = null; try { s = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(file)); } catch { }
            Now = s ?? new Settings(); Now.Mode = Fit(Now.Mode, 0); Now.Language = Now.Language < 0 || Now.Language > L.Ids.Length ? 0 : Now.Language; Now.Blur = Fit(Now.Blur, 1); if (Now.Dark < 0 || Now.Dark >= Skin.Dark.Length) Now.Dark = 0; if (Now.Light < 0 || Now.Light >= Skin.Light.Length) Now.Light = 0; Apply();
        }
        static int Fit(int v, int d) { return v < 0 || v > 2 ? d : v; }
        public static bool Save() { try { File.WriteAllText(file, new JavaScriptSerializer().Serialize(Now)); return true; } catch { return false; } }
        public static void Apply()
        {
            string sys = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName; L.Now = Now.Language == 0 ? sys : L.Ids[Now.Language - 1];
            Theme.Light = Now.Mode == 1 || Now.Mode == 2 && SystemLight(); Theme.Look = Theme.Light ? Skin.Light[Now.Light] : Skin.Dark[Now.Dark];
        }
        static bool SystemLight() { try { return Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1)) == 1; } catch { return true; } }
    }

    /// <summary>One look of the app. The first of each list is the plain black-and-white one.</summary>
    public class Skin
    {
        public readonly string Name; public readonly Color Back, Panel, Line, Ink, Solid, OnSolid; public readonly bool Plain;
        Skin(string name, int back, int panel, int line, int ink, int solid, int on, bool plain = false) { Name = name; Back = Rgb(back); Panel = Rgb(panel); Line = Rgb(line); Ink = Rgb(ink); Solid = Rgb(solid); OnSolid = Rgb(on); Plain = plain; }
        static Color Rgb(int v) { return Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v); }
        // the order is saved in settings.json: add new looks at the end
        public static readonly Skin[] Dark =
        {
            new Skin("기본 다크", 0x121213, 0x1D1D1F, 0x454548, 0xFFFFFF, 0xF4F4F6, 0x0A0A0B, true),
            new Skin("올 블랙", 0x000000, 0x070707, 0x333336, 0xFFFFFF, 0xF4F4F6, 0x0A0A0B, true),
            new Skin("네이비", 0x06080D, 0x0D121C, 0x26324A, 0xE9EDF5, 0x2A4478, 0xF3F6FC),
            new Skin("포레스트", 0x060A08, 0x0D1511, 0x253A2F, 0xE8F0EB, 0x27523C, 0xF1F8F4),
            new Skin("와인", 0x0B0607, 0x180E10, 0x432529, 0xF4E9EA, 0x6B2632, 0xFBF2F3),
            new Skin("딥 퍼플", 0x08070C, 0x12101A, 0x322B49, 0xEDEAF5, 0x463A78, 0xF6F4FC),
            new Skin("딥 틸", 0x05090A, 0x0C1517, 0x23393E, 0xE7F0F1, 0x24525C, 0xF0F8F9),
            new Skin("더스티 로즈", 0x0A0708, 0x171013, 0x40303A, 0xF3EAEE, 0x74475A, 0xFCF3F7),
            new Skin("브론즈", 0x0A0806, 0x17120D, 0x403225, 0xF3ECE4, 0x6E4E2F, 0xFCF5ED),
            new Skin("올리브", 0x080906, 0x13150E, 0x363A26, 0xEFF0E6, 0x525A31, 0xF8F9F0)
        };
        public static readonly Skin[] Light =
        {
            new Skin("기본 라이트", 0xECECEE, 0xF7F7F8, 0xCFCFD3, 0x0E0E0E, 0x141416, 0xFAFAFB, true),
            new Skin("화이트 앤 네이비", 0xE9EBF0, 0xF6F7FA, 0xC7CCD8, 0x151B29, 0x233A68, 0xF5F8FD),
            new Skin("화이트 앤 포레스트", 0xE9ECE9, 0xF6F8F6, 0xC6CFC8, 0x141D18, 0x234A36, 0xF3F9F5)
        };
    }

    /// <summary>The look in use: ink on glass, and one solid for the selected thing.</summary>
    public static class Theme
    {
        public static bool Light; public static Skin Look = Skin.Dark[0];
        public static Color Ink(double a) { var c = Look.Ink; return Color.FromArgb((byte)Math.Round(a * 255), c.R, c.G, c.B); }
        public static Color Solid { get { return Look.Solid; } }
        public static Color SolidHover { get { return !Light && Look.Plain ? Colors.White : Color.FromRgb(Up(Solid.R), Up(Solid.G), Up(Solid.B)); } }
        static byte Up(byte v) { return (byte)(v + (255 - v) * .14); }
        public static Color OnSolid { get { return Look.OnSolid; } }
        public static Color Base { get { return !Light && Look.Plain ? Colors.Black : Look.Back; } }
        /// <summary>What the level of a slider is painted with.</summary>
        public static Color Fill { get { return Look.Plain ? Ink(.92) : Solid; } }
        /// <summary>How much of each colour the glass lets through, and how bright the backdrop behind it is next to the plain look.</summary>
        public static Color Hue { get { var c = Look.Panel; double m = Math.Max(c.R, Math.Max(c.G, c.B)); double k = Light ? 1.8 : 1; return Look.Plain ? Colors.White : Color.FromRgb((byte)(Math.Pow(c.R / m, k) * 255), (byte)(Math.Pow(c.G / m, k) * 255), (byte)(Math.Pow(c.B / m, k) * 255)); } }
        public static double Dim { get { var c = Look.Back; return Light ? 1 : Math.Max(c.R, Math.Max(c.G, c.B)) / 19.0; } }
        /// <summary>The battery colour while charging, the same in every look. Darker on light glass, to stay readable.</summary>
        public static Color Charge { get { return Light ? Color.FromRgb(22, 128, 58) : Color.FromRgb(48, 209, 88); } }
    }
}
