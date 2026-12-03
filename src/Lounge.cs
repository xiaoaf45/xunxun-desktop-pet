using System;
using System.Windows;
using System.Windows.Media;

namespace XunXun;

readonly record struct LoungePose(Vector Gaze, double EyesOpen, double Lick, double Rise, double Settle);

sealed class LoungeSession(double entered)
{
    internal const double SettleDuration = 2.8;
    private readonly Random random = Random.Shared;
    private double nextGroom = entered + Random.Shared.NextDouble() * 3 + 7;
    private double nextBlink = entered + 2.8;
    private double? approachedAt, lastNear, risingAt;
    private Vector gaze;
    internal LoungePose Pose { get; private set; }

    internal void CancelApproach() => approachedAt = lastNear = risingAt = null;

    // Distances are screen DIPs relative to the face; a stationary pointer never wakes the pet.
    internal bool Advance(double now, double dt, Vector offset, bool playing, bool canPursue)
    {
        double distance = offset.Length;
        bool near = distance <= 78;
        if (playing || now - entered < SettleDuration)
        {
            CancelApproach();
        }
        else if (near)
        {
            risingAt = null;
            if (lastNear is null || now - lastNear.Value > .15) approachedAt = now;
            lastNear = now;
        }
        else if (lastNear is { } last && now - last <= 1.1 && canPursue && distance is >= 106 and <= 200
            && approachedAt is { } first && last - first >= .18)
        {
            risingAt ??= now;
        }
        else if (lastNear is { } old && now - old > 1.1)
        {
            approachedAt = lastNear = null;
        }
        if (!canPursue || distance < 96 || distance > 230) risingAt = null;
        var aim = distance < 230 ? new Vector(Math.Clamp(offset.X / 64, -1, 1), Math.Clamp(offset.Y / 52, -1, 1)) : default;
        gaze += (aim - gaze) * (1 - Math.Exp(-12 * dt));
        double blink = Pulse(now - nextBlink, .24);
        if (now >= nextBlink + .24) nextBlink = now + 3 + random.NextDouble() * 2.8;
        double groom = now - nextGroom;
        double lick = 0;
        if (groom >= 0 && groom < 1.22 && !playing && !risingAt.HasValue)
        {
            double beat = groom % .61;
            lick = Pulse(beat, .48);
        }
        if (groom >= 1.22) nextGroom = now + 16 + random.NextDouble() * 17;
        double rise = risingAt is { } t ? Math.Clamp((now - t) / .35, 0, 1) : 0;
        double alertness = .72 + .28 * Math.Clamp((230 - distance) / 100, 0, 1);
        double open = Math.Clamp((now - entered - SettleDuration) / .44, 0, 1) * alertness * (1 - blink) * (1 - .95 * lick);
        Pose = new(gaze, open, lick, rise, Math.Clamp((now-entered)/SettleDuration,0,1));
        return rise >= 1;
    }

    private static double Pulse(double elapsed, double span) =>
        elapsed >= 0 && elapsed <= span ? Math.Pow(Math.Sin(elapsed / span * Math.PI), 1.5) : 0;
}

static class LoungeArt
{
    private static readonly Rect Cell = new(0, 0, 136, 122);

    internal static void Draw(DrawingContext dc, LoungePose pose, bool left, bool stroked)
    {
        dc.PushTransform(new ScaleTransform(left ? -1 : 1, 1, PetArt.CanvasWidth / 2, 0));
        var frames = TabbyMotion.Assets.Value;
        double phase = pose.Rise > 0 ? 1 - pose.Rise : pose.Settle;
        var sprite = frames.Frame("Settle", phase);

        if (phase >= 1 && !stroked)
        {
            if (pose.Lick >= .08)
                sprite = frames.Frame("LoungeGroom", pose.Lick);
            else if (pose.EyesOpen >= .12)
            {
                int eye = pose.EyesOpen switch
                {
                    < .30 => 5,
                    < .50 => 6,
                    < .68 => 7,
                    _ => Glance(pose.Gaze, left)
                };
                sprite = frames.Frame("LoungeLook", eye / 8d);
            }
        }
        dc.DrawImage(sprite, Cell);
        dc.Pop();
    }

    private static int Glance(Vector gaze, bool left)
    {
        // Project the pointer onto the eye axes of the tilted, resting head.
        double x = left ? -gaze.X : gaze.X;
        double horizontal = .83 * x + .56 * gaze.Y;
        double vertical = -.56 * x + .83 * gaze.Y;
        if (Math.Max(Math.Abs(horizontal), Math.Abs(vertical)) < .28) return 0;
        return Math.Abs(horizontal) > Math.Abs(vertical)
            ? horizontal < 0 ? 1 : 2
            : vertical < 0 ? 3 : 4;
    }
}
