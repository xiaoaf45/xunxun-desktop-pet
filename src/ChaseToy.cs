using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace XunXun;

// A layered, click-through tool window lets the toy accompany the pointer over other apps.
sealed class ChaseToy : Window
{
    private readonly IntPtr handle;

    internal ChaseToy(Window owner)
    {
        Owner = owner;
        Width = Height = 24;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowActivated = false;
        Focusable = false;
        ShowInTaskbar = false;
        Topmost = true;
        IsHitTestVisible = false;
        Content = new Image { Source = Yarn, IsHitTestVisible = false };
        handle = new WindowInteropHelper(this).EnsureHandle();
        const int exStyle = -20;
        const int transparent = 0x20, toolWindow = 0x80, noActivate = 0x08000000;
        SetWindowLong(handle, exStyle, GetWindowLong(handle, exStyle) | transparent | toolWindow | noActivate);
    }

    internal static DrawingImage Yarn { get; } = DrawYarn();

    private static DrawingImage DrawYarn()
    {
        var wool = new DrawingGroup();
        var draw = new PetDrawing();
        using (var dc = wool.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 24, 24));
            draw.Shape(dc, "M14,16 Q18,17 16,20 Q15,23 21,21", null, "#965850", 1.5);
            draw.Oval(dc, 10, 10, 8.2, 8.2, "#F58C74", "#724C54", 1.3);
            draw.Shape(dc, "M3,8 Q7,10 11,17 M4,5 Q11,9 14,16 M7,3 Q13,6 17,12", null, "#FFC09A", 1.35);
            draw.Shape(dc, "M11,3 Q15,4 17,7 M3,12 Q4,15 7,17", null, "#B76465", 1);
        }
        wool.Freeze();
        var image = new DrawingImage(wool);
        image.Freeze();
        return image;
    }

    internal void Follow(System.Drawing.Point cursor, System.Drawing.Rectangle work)
    {
        // Screen bounds and SetWindowPos both use the native coordinate system.
        var monitor = MonitorFromPoint(cursor, 2);
        double scale = GetDpiForMonitor(monitor, 0, out uint dpi, out _) == 0
            ? dpi / 96d : VisualTreeHelper.GetDpi(this).DpiScaleX;
        int size = (int)Math.Ceiling(Width * scale);
        int inset = (int)Math.Round(4 * scale);
        int x = cursor.X + inset + size <= work.Right ? cursor.X + inset : cursor.X - inset - size;
        int y = cursor.Y + inset + size <= work.Bottom ? cursor.Y + inset : cursor.Y - inset - size;
        SetWindowPos(handle, IntPtr.Zero, Math.Max(x, work.Left), Math.Max(y, work.Top), 0, 0, 0x0015);
        if (!IsVisible) Show();
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(System.Drawing.Point point, uint flags);
    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int kind, out uint dpiX, out uint dpiY);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int w, int h, uint flags);
}
