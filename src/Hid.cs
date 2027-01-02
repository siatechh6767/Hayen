using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Hayen
{
    public class Device
    {
        public string Path = "", Name = "HID Device";
        public int Vendor, Product, Page, Usage, Input, Output, Feature;
        public int[] FeatureIds = new int[0]; // report numbers this interface accepts
        public Device Pause;                 // sibling interface that takes report 3 (pause and resume input)

        public bool IsMouse { get { return Vendor == 0x93A && (Product == 0xE020 || Product == 0xEA01 || Product == 0xEB01) && Page >= 0xFF00 && Feature >= 16 && Feature <= 256 && Array.IndexOf(FeatureIds, 6) >= 0; } }
        /// <summary>One product exposes several interfaces, and each takes only its own reports.</summary>
        public static void Pair(List<Device> l)
        {
            foreach (var m in l) if (m.IsMouse) m.Pause = l.Find(x => x.Vendor == m.Vendor && x.Product == m.Product && Unit(x) == Unit(m) && x.Feature >= 64 && Array.IndexOf(x.FeatureIds, 3) >= 0);
        }
        static string Unit(Device d) { var m = System.Text.RegularExpressions.Regex.Match(d.Path, @"mi_\w\w", System.Text.RegularExpressions.RegexOptions.IgnoreCase); return m.Value.ToLowerInvariant(); }
        public bool IsShark { get { return Vendor == 0x1D57 && (Product == 0xFA60 || Product == 0xFA61) && Page == 0x0B && Feature >= 56; } }
        public bool IsLogi { get { return Vendor == 0x046D && Page >= 0xFF00 && Input == 20 && Output == 20; } }
        /// <summary>Plugged in or paired by the user: not the laptop's own keyboard and touchpad, nor G HUB's virtual devices.</summary>
        public bool External { get { string p = Path.ToLowerInvariant(); if (Vendor == 0x046D && (Product == 0xC231 || Product == 0xC232)) return false; return !p.Contains("hid#") || p.Contains("vid_") || p.Contains("vid&"); } }
        public int Id { get { return Vendor << 16 | Product; } }
        /// <summary>ATK and VXE, older (FF02) or newer (FF05) kind. Other makers share vendor 3554; the mouse itself settles which it is.</summary>
        public bool IsAtk { get { return (Vendor == 0x373B || Vendor == 0x3554) && (Page == 0xFF02 && Usage == 2 && Input == 17 && Output == 17 || Page == 0xFF05 && Input == 64 && Output == 64) || Vendor == 0x3710 && Page >= 0xFF00 && Input == 17 && Output == 17 || Vendor == 0x379A && Product == 0x0CEC && Page == 0xFF02 && Usage == 2 && Input == 17 && Output == 17 || AtkSession.Split(this); } }
        public bool IsRazer { get { return RazerSession.Fits(this); } }
        public bool AnyMouse { get { return IsMouse || IsShark || IsLogi || IsAtk || IsRazer || Made; } }
        /// <summary>Handled by one of the drivers listed in Maker.</summary>
        public bool Made { get { return Maker.Of(this) != null; } }
        /// <summary>These read, change and check by themselves, and share one way through the app.</summary>
        public bool Keeps { get { return IsAtk || IsRazer || Made; } }
        /// <summary>Through a receiver, so silence may just mean asleep.</summary>
        public bool Air { get { return IsAtk ? AtkSession.Wireless(this) : IsRazer ? RazerSession.Wireless(this) : Made && Maker.Of(this).Air(this); } }
        public bool IsFgg { get { return Vendor == 0x28E9 && Page == 0xFF87 && Usage == 0x20 && Input == 64 && Output == 64; } }
        public bool IsDeer { get { return Vendor == 0x352D && Page == 0xFF00 && Input == 64 && Output == 64; } }
        /// <summary>A magnetic keyboard handled by one of the drivers listed in Hall.</summary>
        public bool IsHall { get { return Hall.Of(this) != null; } }
        public bool IsKeyboard { get { return IsVia || IsFgg || IsDeer || IsHall || (Vendor == 0x28E9 && Product == 0x3008) || (Vendor == 0x36B0 && Product == 0x3035); } }
        public bool IsVia { get { return Page == 0xFF60 && Usage == 0x61 && Input == 33 && Output == 33; } }
        public override string ToString() { return string.Format("{0} | {1:X4}:{2:X4} | {3:X4}:{4:X4} | feature {5}", Name, Vendor, Product, Page, Usage, Feature); }
    }

    /// <summary>One open HID handle. The simulator implements this too.</summary>
    public interface IPipe : IDisposable
    {
        void Write(byte[] report);
        byte[] Read(int size);
        byte[] Read(int size, int ms);
        bool SetFeature(byte[] report);
        bool GetFeature(byte[] report);
    }

    public interface IBus
    {
        List<Device> List();
        IPipe Open(Device d, bool overlapped);
    }

    public class HidBus : IBus
    {
        [StructLayout(LayoutKind.Sequential)] struct InterfaceData { public int Size; public Guid Guid; public int Flags; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)] struct Attr { public int Size; public ushort Vendor, Product, Version; }
        [StructLayout(LayoutKind.Sequential)] struct Caps { public ushort Usage, Page, Input, Output, Feature; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 27)] public ushort[] Rest; }
        [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int type, byte[] v, ref ushort n, IntPtr p);
        static int[] Ids(IntPtr p, int count) { if (count == 0) return new int[0]; var n = (ushort)count; var v = new byte[72 * count]; if (HidP_GetValueCaps(2, v, ref n, p) != 0x110000) return new int[0]; var r = new List<int>(); for (int i = 0; i < n; i++) if (!r.Contains(v[i * 72 + 2])) r.Add(v[i * 72 + 2]); return r.ToArray(); }
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle h, ref Attr a);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, out Caps c);
        [DllImport("hid.dll")] static extern bool HidD_GetProductString(SafeFileHandle h, byte[] data, int len);
        [DllImport("hid.dll")] static extern bool HidD_SetFeature(SafeFileHandle h, byte[] data, int len);
        [DllImport("hid.dll")] static extern bool HidD_GetFeature(SafeFileHandle h, byte[] data, int len);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr parent, int flags);
        [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr d, ref Guid guid, int i, ref InterfaceData data);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref InterfaceData data, IntPtr detail, int size, out int needed, IntPtr dev);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr sa, uint mode, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadFile(SafeFileHandle h, IntPtr buf, int n, IntPtr got, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(SafeFileHandle h, IntPtr buf, int n, IntPtr got, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetOverlappedResult(SafeFileHandle h, IntPtr ov, out int n, bool wait);
        [DllImport("kernel32.dll")] static extern bool CancelIoEx(SafeFileHandle h, IntPtr ov);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateEvent(IntPtr sa, bool manual, bool initial, string name);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);

        public List<Device> List()
        {
            var result = new List<Device>();
            Guid guid; HidD_GetHidGuid(out guid);
            IntPtr set = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, 0x12);
            if (set == new IntPtr(-1)) throw new Exception("HID 목록을 읽을 수 없습니다.");
            try
            {
                for (int i = 0; ; i++)
                {
                    var d = new InterfaceData(); d.Size = Marshal.SizeOf(typeof(InterfaceData));
                    if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, i, ref d)) break;
                    int needed; SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out needed, IntPtr.Zero);
                    if (needed < 8) continue;
                    IntPtr detail = Marshal.AllocHGlobal(needed);
                    try
                    {
                        Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(set, ref d, detail, needed, out needed, IntPtr.Zero)) continue;
                        string path = Marshal.PtrToStringUni(IntPtr.Add(detail, 4));
                        using (var h = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                        {
                            if (h.IsInvalid) continue;
                            var a = new Attr(); a.Size = Marshal.SizeOf(typeof(Attr));
                            if (!HidD_GetAttributes(h, ref a)) continue;
                            IntPtr pp; if (!HidD_GetPreparsedData(h, out pp)) continue;
                            Caps c; int ok; int[] ids = null; try { ok = HidP_GetCaps(pp, out c); if (ok == 0x110000) ids = Ids(pp, c.Rest[25]); } finally { HidD_FreePreparsedData(pp); }
                            if (ok != 0x110000) continue;
                            var name = new byte[256];
                            string n = HidD_GetProductString(h, name, name.Length) ? System.Text.Encoding.Unicode.GetString(name) : "HID Device";
                            int z = n.IndexOf('\0'); if (z >= 0) n = n.Substring(0, z);
                            result.Add(new Device { Path = path, Name = n, Vendor = a.Vendor, Product = a.Product, Page = c.Page, Usage = c.Usage, Input = c.Input, Output = c.Output, Feature = c.Feature, FeatureIds = ids });
                        }
                    }
                    finally { Marshal.FreeHGlobal(detail); }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            Device.Pair(result); return result;
        }

        // Windows keeps pointer interfaces to itself: they open without read and write rights, which feature reports do not need
        public IPipe Open(Device d, bool overlapped)
        {
            var h = CreateFile(d.Path, d.IsRazer || d.Made && Maker.Of(d).Shared(d) || d.IsHall && Hall.Of(d).Shared(d) ? 0 : 0xC0000000, 3, IntPtr.Zero, 3, overlapped ? 0x40000000u : 0u, IntPtr.Zero);
            if (h.IsInvalid) { int e = Marshal.GetLastWin32Error(); h.Dispose(); throw new Exception(new System.ComponentModel.Win32Exception(e).Message); }
            return new Pipe(h);
        }

        class Pipe : IPipe
        {
            readonly SafeFileHandle h;
            public Pipe(SafeFileHandle h) { this.h = h; }
            public void Write(byte[] r) { Transfer(r, r.Length, true, 900); }
            public byte[] Read(int size) { return Read(size, 900); }
            public byte[] Read(int size, int ms) { var b = new byte[size]; Transfer(b, size, false, ms); return b; }
            public bool SetFeature(byte[] r) { return HidD_SetFeature(h, r, r.Length); }
            public bool GetFeature(byte[] r) { return HidD_GetFeature(h, r, r.Length); }
            public void Dispose() { h.Dispose(); }

            // Overlapped transfer with a time limit, buffers kept outside the GC heap.
            void Transfer(byte[] data, int size, bool write, int ms)
            {
                IntPtr ev = CreateEvent(IntPtr.Zero, true, false, null);
                if (ev == IntPtr.Zero) throw new Exception("CreateEvent failed");
                IntPtr buf = Marshal.AllocHGlobal(size), ov = Marshal.AllocHGlobal(32);
                try
                {
                    for (int i = 0; i < 32; i++) Marshal.WriteByte(ov, i, 0);
                    Marshal.WriteIntPtr(ov, 8 + 2 * IntPtr.Size, ev); // OVERLAPPED.hEvent
                    if (write) Marshal.Copy(data, 0, buf, size);
                    bool done = write ? WriteFile(h, buf, size, IntPtr.Zero, ov) : ReadFile(h, buf, size, IntPtr.Zero, ov);
                    int n;
                    if (!done)
                    {
                        int e = Marshal.GetLastWin32Error();
                        if (e != 997) throw new Exception(new System.ComponentModel.Win32Exception(e).Message);
                        if (WaitForSingleObject(ev, (uint)ms) != 0)
                        {
                            CancelIoEx(h, ov); GetOverlappedResult(h, ov, out n, true);
                            throw new Exception("HID timeout");
                        }
                    }
                    if (!GetOverlappedResult(h, ov, out n, false)) throw new Exception("HID transfer failed");
                    if (n != size) throw new Exception("Unexpected HID size " + n);
                    if (!write) Marshal.Copy(buf, data, 0, size);
                }
                finally { Marshal.FreeHGlobal(buf); Marshal.FreeHGlobal(ov); CloseHandle(ev); }
            }
        }
    }
}
