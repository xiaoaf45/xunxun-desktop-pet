using System;
using System.Windows;

namespace XunXun;

sealed class CatPointer
{
    private bool approached;
    private double sniffUntil;

    public PointerPose Pose(double now, double distanceSquared, bool walking, double? hoveredFor)
    {
        if (distanceSquared > 152 * 152) Reset();
        if (walking) return PointerPose.None;
        if (hoveredFor > 1.35) return PointerPose.Paw;
        if (distanceSquared > 125 * 125 || hoveredFor is not null) return PointerPose.None;
        if (!approached)
        {
            approached = true;
            sniffUntil = now + .48;
        }
        return now < sniffUntil ? PointerPose.Sniff : PointerPose.None;
    }

    public static bool HitsPaw(Point press, Point pad, double scale = 1)
    {
        double radius = Math.Clamp(9 / scale, 15, 22);
        return (press - pad).LengthSquared <= radius * radius;
    }

    public void Reset()
    {
        approached = false;
        sniffUntil = 0;
    }
}
