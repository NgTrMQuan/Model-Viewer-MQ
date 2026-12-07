using System;
using System.Runtime.InteropServices;

namespace MKKit
{
    /// <summary>Hop thoai Windows goi thang user32 (khong can Windows Forms).</summary>
    internal static class Dialog
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

        private const uint MB_OK = 0x0, MB_YESNO = 0x4, MB_ICONINFO = 0x40, MB_ICONWARN = 0x30, MB_TOPMOST = 0x40000;
        private const int IDYES = 6;

        public static void Info(string text) => MessageBoxW(IntPtr.Zero, text, "MK Kit", MB_OK | MB_ICONINFO | MB_TOPMOST);
        public static void Warn(string text) => MessageBoxW(IntPtr.Zero, text, "MK Kit", MB_OK | MB_ICONWARN | MB_TOPMOST);
        public static bool YesNo(string text) => MessageBoxW(IntPtr.Zero, text, "MK Kit", MB_YESNO | MB_ICONINFO | MB_TOPMOST) == IDYES;
    }
}
