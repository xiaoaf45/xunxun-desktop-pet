using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using Pixel = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;

namespace XunXun;

static class DropEdge
{
    // Called once on a real drop. All comparisons use native screen pixels.
    internal static bool At(Pixel point)
    {
        var screen = Forms.Screen.FromPoint(point);
        int margin = (int)Math.Ceiling(14 * WindowsNative.MonitorScale(point, 1));
        if (Near(screen.WorkingArea, point, margin) || Near(screen.Bounds, point, margin)) return true;

        var own = new HashSet<IntPtr>();
        foreach (Window w in Application.Current.Windows) own.Add(new WindowInteropHelper(w).Handle);
        bool matched = false;
        EnumWindows((hwnd, _) =>
        {
            if (own.Contains(hwnd) || !WindowsNative.IsWindowVisible(hwnd) || IsIconic(hwnd)) return true;
            if (DwmGetWindowAttribute(hwnd, 14, out int cloaked, 4) == 0 && cloaked != 0) return true;
            if (DwmGetWindowAttribute(hwnd, 9, out NativeRect r, 16) != 0 && !GetWindowRect(hwnd, out r)) return true;
            var rect = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            int style = GetWindowLong(hwnd, -16);
            bool ordinary = (style & 0x00C00000) == 0x00C00000 || (style & 0x00040000) != 0;
            matched = ordinary && (GetWindowLong(hwnd, -20) & 0x80) == 0 && Near(rect, point, margin);
            return !matched && !rect.Contains(point);
        }, IntPtr.Zero);
        return matched;
    }

    internal static bool Near(Rectangle r, Pixel p, int margin)
    {
        if (r.Width <= 0 || r.Height <= 0) return false;
        bool beside = Math.Min(Math.Abs(p.X - r.Left), Math.Abs(p.X - r.Right)) <= margin;
        bool above = Math.Min(Math.Abs(p.Y - r.Top), Math.Abs(p.Y - r.Bottom)) <= margin;
        return (beside && p.Y >= r.Top - margin && p.Y <= r.Bottom + margin)
            || (above && p.X >= r.Left - margin && p.X <= r.Right + margin);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }
    private delegate bool EnumProc(IntPtr hwnd, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr data);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out NativeRect rect, int size);
}
