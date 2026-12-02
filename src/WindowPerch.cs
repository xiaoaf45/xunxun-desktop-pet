using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using Pixel = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;

namespace XunXun;

sealed class WindowPerch
{
    private readonly IntPtr target;
    private readonly uint process;
    private readonly double fraction;
    private const int LeftMargin = 70, CaptionButtonsMargin = 165;

    private WindowPerch(IntPtr target, uint process, double fraction) =>
        (this.target, this.process, this.fraction) = (target, process, fraction);

    // WindowFromPoint at release would usually hit the pet itself. Inspect the windows behind it in z-order.
    internal static WindowPerch? At(Pixel drop)
    {
        var own = new HashSet<IntPtr>();
        foreach (Window window in Application.Current.Windows)
            own.Add(new WindowInteropHelper(window).Handle);
        WindowPerch? found = null;
        EnumWindows((hwnd, _) =>
        {
            if (own.Contains(hwnd) || !Frame(hwnd, out var frame)) return true;
            double dpi = Math.Max(96, GetDpiForWindow(hwnd)) / 96d;
            if (drop.X < frame.Left || drop.X >= frame.Right || drop.Y < frame.Top - 12 * dpi || drop.Y >= frame.Bottom)
                return true;
            int style = GetWindowLong(hwnd, -16);
            bool normal = ((style & 0x00C00000) == 0x00C00000 || (style & 0x00040000) != 0)
                && (GetWindowLong(hwnd, -20) & 0x80) == 0;
            if (normal && drop.Y <= frame.Top + 24 * dpi && frame.Width >= (LeftMargin + CaptionButtonsMargin) * dpi)
            {
                GetWindowThreadProcessId(hwnd, out var pid);
                found = new WindowPerch(hwnd, pid, (drop.X - frame.Left) / (double)frame.Width);
            }
            // A window body under the pointer occludes the windows behind it.
            return found is null && drop.Y < frame.Top;
        }, IntPtr.Zero);
        return found;
    }

    internal bool TryPosition(double petHeightDip, out Pixel point, out bool inner)
    {
        point = default;
        inner = false;
        GetWindowThreadProcessId(target, out var pid);
        if (pid != process || !Frame(target, out var frame)) return false;
        double scale = Math.Max(96, GetDpiForWindow(target)) / 96d;
        if (frame.Width < (LeftMargin + CaptionButtonsMargin) * scale) return false;
        int x = (int)Math.Clamp(frame.Left + fraction * frame.Width, frame.Left + LeftMargin * scale,
            frame.Right - CaptionButtonsMargin * scale);
        var edge = new Pixel(x, frame.Top + 1);
        var work = Forms.Screen.FromPoint(edge).WorkingArea;
        double petScale = WindowsNative.MonitorScale(edge, scale);
        return Place(frame, work, scale, petScale, x, petHeightDip, out point, out inner);
    }

    internal static bool Place(Rectangle frame, Rectangle work, double scale, double petScale,
        int x, double petHeightDip, out Pixel point, out bool inner)
    {
        point = default;
        inner = false;
        int safeLeft = Math.Max(work.Left + (int)(64 * petScale), frame.Left + (int)(LeftMargin * scale));
        int safeRight = Math.Min(work.Right - (int)(64 * petScale), frame.Right - (int)(CaptionButtonsMargin * scale));
        if (safeLeft > safeRight || frame.Bottom < work.Top || frame.Top >= work.Bottom) return false;
        // If the outer ledge has no headroom, settle just inside the top edge.
        int height = (int)Math.Ceiling(petHeightDip * petScale);
        inner = frame.Top - work.Top < height;
        int line = inner ? Math.Max(frame.Top, work.Top) + (int)(32 * scale) + height : frame.Top;
        point = new Pixel(Math.Clamp(x, safeLeft, safeRight), line);
        return line < Math.Min(work.Bottom, frame.Bottom);
    }

    private static bool Frame(IntPtr hwnd, out Rectangle frame)
    {
        frame = default;
        if (!WindowsNative.IsWindowVisible(hwnd) || IsIconic(hwnd)) return false;
        if (DwmGetWindowAttribute(hwnd, 14, out int cloaked, 4) == 0 && cloaked != 0) return false;
        if (DwmGetWindowAttribute(hwnd, 9, out NativeRect bounds, 16) != 0 && !GetWindowRect(hwnd, out bounds))
            return false;
        frame = Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
        return frame.Width > 0 && frame.Height > 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }
    private delegate bool EnumProc(IntPtr hwnd, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr data);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect bounds);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint process);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out NativeRect bounds, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);
}
