using System;
using System.Windows;

namespace XunXun;

readonly record struct CatLook(Vector Head, Vector Eyes, int Lid);

// Store direction in screen space. Mirroring is applied once when choosing a rendered view.
sealed class CatAttention
{
    private Vector head;
    private Vector eyes;
    private double blinkAt = 2.3;
    private int blinkNumber;

    internal CatLook Step(Vector offset, bool tracking, double time, double frame)
    {
        var target = tracking
            ? new Vector(Math.Clamp(offset.X / 90, -1, 1), Math.Clamp(offset.Y / 85, -1, 1))
            : new Vector(.42 * Math.Sin(time * .87), .16 * Math.Sin(time * .63));
        eyes += (target - eyes) * (1 - Math.Exp(-frame * 30));
        head += (target - head) * (1 - Math.Exp(-frame * 5.6));
        double elapsed = time - blinkAt;
        int lid = elapsed switch { >= 0 and < .046 => 1, >= .046 and < .108 => 2, >= .108 and < .192 => 1, _ => 0 };
        if (elapsed >= .192)
        {
            blinkNumber++;
            blinkAt = time + (blinkNumber % 4 == 0 ? .30 : 2.8 + .85 * Math.Sin(blinkNumber * 1.78));
        }
        return new(head, eyes, lid);
    }
}
