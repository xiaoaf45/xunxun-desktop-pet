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
    // Coordinates are in the original curled cell (136 x 122 DIPs). The dark sleeping
    // lashes form the lower lids. Only the apertures, pupils and tongue are animated.
    private static readonly Geometry[] apertures = new Geometry[17];
    private static readonly Geometry[] lashes = new Geometry[17];
    private static readonly Brush iris = Gradient("#402117", "#BF763B");
    private static readonly Brush pupil = Gradient("#24130F", "#4E2514");
    private static readonly Brush ivory = Gradient("#E9CDAA", "#FFF0D7");
    private static readonly Brush tongueColor = Gradient("#BC655E", "#F5ABA0");
    private static readonly Geometry tongue = Geometry.Parse(
        "M-2.4,0 Q-.1,-1.3 2.3,-.1 C3.4,3 1.8,7.4 .7,9.5 Q-.5,12 -2.5,10.4 C-4.3,9 -3.6,6.5 -3,4 Z");
    private static readonly Pen upper = new(new SolidColorBrush(Color.FromRgb(80, 39, 20)), .86)
    { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

    static LoungeArt()
    {
        upper.Freeze();
        for (int i = 0; i < apertures.Length; i++)
        {
            double v = i / 16d;
            var a = new Point(0, 0);
            var b = new Point(20, 0);
            var l = new Point(4 - 2.4 * v, 2.2 - 14.1 * v);
            var r = new Point(14 + 3.5 * v, 3.0 - 14.3 * v);
            var shape = new StreamGeometry();
            using (var g = shape.Open())
            {
                g.BeginFigure(a, true, true);
                g.BezierTo(l, r, b, true, false);
                g.BezierTo(new(16, 3 + 3.9 * v), new(3, 2.2 + 4.2 * v), a, true, false);
            }
            shape.Freeze(); apertures[i] = shape;
            var line = new StreamGeometry();
            using (var g = line.Open()) { g.BeginFigure(a, false, false); g.BezierTo(l, r, b, true, false); }
            line.Freeze(); lashes[i] = line;
        }
    }

    private static Brush Gradient(string top, string bottom)
    {
        var b = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(top),
            (Color)ColorConverter.ConvertFromString(bottom), 90);
        b.Freeze(); return b;
    }

    internal static void Draw(DrawingContext dc, PetDrawing draw, LoungePose pose, bool left, bool stroked)
    {
        dc.PushTransform(new ScaleTransform(left ? -1 : 1, 1, PetArt.CanvasWidth / 2, 0));
        var frames = TabbyMotion.Assets.Value;
        if (pose.Settle < 1)
        {
            dc.DrawImage(frames.Frame("Settle",pose.Settle),new Rect(0,0,136,122));
            dc.Pop();
            return;
        }
        dc.DrawImage(frames.Frame("Rest", pose.Rise > .5 ? 0 : 1), new Rect(0, 0, 136, 122));
        if (pose.Rise <= .5)
        {
            Vector gaze = new(left ? -pose.Gaze.X : pose.Gaze.X, pose.Gaze.Y);
            int lid = (int)Math.Round(Math.Clamp(stroked ? 0 : pose.EyesOpen, 0, 1) * 16);
            if (lid > 0)
            {
                Eye(dc, draw, new(58.9, 64.5), 44, .96, gaze, lid);
                Eye(dc, draw, new(83.2, 85.8), 27, .90, gaze, lid);
            }
            if (pose.Lick > .015 && !stroked)
            {
                dc.PushTransform(new TranslateTransform(73.6, 88.5));
                dc.PushTransform(new RotateTransform(14 + 7 * pose.Lick));
                dc.PushTransform(new ScaleTransform(.82 + .16 * pose.Lick, pose.Lick));
                draw.Oval(dc, 0, .25, 2.35, .95, "#A45848");
                dc.DrawGeometry(tongueColor, null, tongue);
                draw.Shape(dc, "M0,1 Q-.4,3.9 -1.1,5.2", null, "#D27C72", .42);
                dc.Pop(); dc.Pop(); dc.Pop();
            }
        }
        dc.Pop();
    }

    private static void Eye(DrawingContext dc, PetDrawing draw, Point start, double angle, double scale, Vector gaze, int lid)
    {
        double radians = angle * Math.PI / 180;
        double x = 10.4 + 3.1 * (gaze.X * Math.Cos(radians) + gaze.Y * Math.Sin(radians));
        double y = -1.6 + 1.65 * (-gaze.X * Math.Sin(radians) + gaze.Y * Math.Cos(radians));
        dc.PushTransform(new TranslateTransform(start.X, start.Y));
        dc.PushTransform(new RotateTransform(angle));
        dc.PushTransform(new ScaleTransform(scale, scale));
        var opening = apertures[lid];
        dc.DrawGeometry(ivory, null, opening);
        dc.PushClip(opening);
        dc.DrawEllipse(iris, null, new Point(x, y + .35), 7.6, 7.9);
        dc.DrawEllipse(pupil, null, new Point(x + .2, y - .2), 4.95, 5.85);
        draw.Oval(dc, x - 1.9, y - 2.8, 1.25, 1.45, "#FFF7E5");
        dc.Pop();
        dc.DrawGeometry(null, upper, lashes[lid]);
        dc.Pop(); dc.Pop(); dc.Pop();
    }
}
