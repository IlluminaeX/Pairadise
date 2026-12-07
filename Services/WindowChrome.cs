using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Pairadise.Services;

/// <summary>Themes the native title bar to match the app (dark mode + custom caption colours on Windows 11).</summary>
static class TitleBar
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    const int UseImmersiveDarkMode = 20;
    const int BorderColor = 34;
    const int CaptionColor = 35;
    const int TextColor = 36;

    // COLORREF is 0x00BBGGRR
    static int Rgb(byte r, byte g, byte b) => r | (g << 8) | (b << 16);

    public static void Apply(Window window)
    {
        window.SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            Set(hwnd, UseImmersiveDarkMode, 1);
            Set(hwnd, CaptionColor, Rgb(0x0A, 0x0D, 0x14));
            Set(hwnd, TextColor, Rgb(0xE6, 0xED, 0xF7));
            Set(hwnd, BorderColor, Rgb(0x1F, 0x2A, 0x44));
        };
    }

    static void Set(IntPtr hwnd, int attr, int value)
    {
        try { DwmSetWindowAttribute(hwnd, attr, ref value, sizeof(int)); } catch { }
    }
}
