using System;
using System.Windows;
using System.Windows.Input;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XunXun;

static class PetCursors
{
    public static Cursor Open { get; } = Load("pet-hand.cur");
    public static Cursor Pressed { get; } = Load("pet-press.cur");

    private static readonly Lazy<Cursor> yarn = new(CreateYarn);
    public static Cursor Yarn => yarn.Value;

    private static Cursor CreateYarn()
    {
        // A CUR directory followed by one 32-bit PNG image. The ball centre is the hotspot.
        const byte size = 24;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
            dc.DrawImage(ChaseToy.Yarn, new Rect(0, 0, size, size));
        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var payload = new MemoryStream();
        png.Save(payload);
        using var cur = new MemoryStream();
        using var writer = new BinaryWriter(cur);
        writer.Write((ushort)0); writer.Write((ushort)2); writer.Write((ushort)1);
        writer.Write(size); writer.Write(size); writer.Write((ushort)0);
        writer.Write((ushort)10); writer.Write((ushort)10);
        writer.Write((uint)payload.Length); writer.Write(22u);
        payload.WriteTo(cur);
        cur.Position = 0;
        return new Cursor(cur, scaleWithDpi: true);
    }

    private static Cursor Load(string name)
    {
        using var stream = typeof(PetCursors).Assembly.GetManifestResourceStream("XunXun.Assets." + name);
        if (stream is null) return Cursors.Hand;
        try { return new Cursor(stream, scaleWithDpi: true); }
        catch (ArgumentException) { return Cursors.Hand; }
    }
}

sealed class HighFivePointer(Point cursor, Point contact)
{
    private Point last = cursor;
    private readonly Vector offset = cursor - contact;

    internal bool TryFollow(Point current, Point contact, double elapsed, out Point target)
    {
        target = current;
        // Input from the user takes precedence over the animation.
        if ((current - last).LengthSquared > 9 || elapsed >= Play.HighFive.Duration()) return false;

        double blend = Math.Clamp(elapsed / 0.28, 0, 1);
        double remaining = 1 - blend * blend * (3 - 2 * blend);
        var position = contact + offset * remaining;
        target = new Point(Math.Round(position.X), Math.Round(position.Y));
        last = target;
        return true;
    }
}
