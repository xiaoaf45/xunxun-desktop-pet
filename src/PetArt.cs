using System;
using System.Windows;
using System.Windows.Media;

namespace XunXun;

enum Play { None, Pat, Feed, Fetch, Dance, Nap, Wake, Rub, HighFive, Drink, Stretch, Newspaper, Umbrella }
enum PointerPose { None, Sniff, Paw }
enum RoamTrick { None, Hop, Dribble, Kick }

readonly record struct RoamPose(RoamTrick Trick, double Progress);

sealed class RoamTricks(Random? random = null)
{
    private static readonly (RoamTrick Trick, double Duration)[] Sequence =
        [(RoamTrick.Hop, 1.55), (RoamTrick.Dribble, 2.5), (RoamTrick.Kick, 1.7)];
    private readonly Random random = random ?? Random.Shared;
    private int next;
    private double startsAt = 3.5;
    private double? activeSince;

    public RoamPose Update(double elapsed, bool free, bool allowHop = true)
    {
        if (!allowHop && next == 0)
        {
            next = 1;
            activeSince = null;
        }
        if (activeSince is { } started)
        {
            var (trick, duration) = Sequence[next];
            if (free && elapsed - started < duration)
                return new RoamPose(trick, (elapsed - started) / duration);

            next = (next + 1) % Sequence.Length;
            activeSince = null;
            startsAt = elapsed + 4 + random.NextDouble() * 4;
        }
        if (!free || elapsed < startsAt) return default;
        activeSince = elapsed;
        return new RoamPose(Sequence[next].Trick, 0);
    }
}

static class PlayTiming
{
    public static double Duration(this Play activity) => activity switch
    {
        Play.Pat => 1.05,
        Play.Feed => 1.75,
        Play.Fetch => 2.0,
        Play.Dance => 2.9,
        Play.Nap => double.PositiveInfinity,
        Play.Wake => 0.8,
        Play.Rub => 1.45,
        Play.HighFive => 1.15,
        Play.Drink => 2.25,
        Play.Stretch => 2.3,
        Play.Newspaper => 2.25,
        Play.Umbrella => 2.7,
        _ => 0
    };
}

sealed class PetArt : FrameworkElement
{
    internal const double CanvasWidth = 136;
    private readonly PetDrawing draw = new();
    private PetAppearance appearance = PetAppearances.Default;
    private const string Ink = "#282744";
    private const string Mint = "#8FF2D0";
    private const string Peach = "#FFAA78";
    private const string Purple = "#B8A6FC";

    internal PetAppearance Appearance
    {
        get => appearance;
        set
        {
            appearance = value;
            InvalidateVisual();
        }
    }

    public double Time { get; set; }
    public Play Activity { get; set; }
    public RoamPose RoamPose { get; set; }
    public bool IsBeingDragged { get; set; }
    public double PlayTime { get; set; }
    public bool FacingLeft { get; set; }
    public bool Walking { get; set; }
    private double? noticeSince;
    internal bool HoldingNotice
    {
        get => noticeSince.HasValue;
        set => noticeSince = value ? noticeSince ?? Time : null;
    }
    internal double WalkDistance { get; private set; }
    private bool spriteWalking;
    private double horizontalTravel = 1;
    private double walkRun;
    private double lastWalkAt;
    internal CatLook CatLook { get; set; }
    internal double RunPhase { get; set; } = -1;
    internal double? PerchTime { get; set; }
    internal bool InnerLedge { get; set; }
    internal const double ClimbDuration = .88;
    public Vector LookAt { get; set; }
    public PointerPose PointerPose { get; set; }

    public PetArt()
    {
        Width = CanvasWidth;
        Height = 122;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        Cursor = PetCursors.Open;
    }

    internal void AdvanceWalk(Vector movement)
    {
        double distance = movement.Length;
        if (distance > 0 && !spriteWalking) walkRun = 0;
        spriteWalking = distance > 0;
        if (!spriteWalking) return;
        WalkDistance += distance;
        walkRun += distance;
        lastWalkAt = Time;
        horizontalTravel = Math.Abs(movement.X) / distance;
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (HoldingNotice && !IsBeingDragged &&
            Activity is not (Play.Drink or Play.Stretch or Play.Newspaper or Play.Umbrella))
        {
            DrawNoticePose(dc);
            return;
        }
        if (PerchTime is { } perched && Activity == Play.None && !IsBeingDragged)
        {
            DrawPerch(dc, perched);
            return;
        }
        if (Appearance is ISpritePetAppearance sprite)
        {
            double weight = Math.Min(walkRun / 7, 1) * Math.Clamp(1 - (Time - lastWalkAt) / .17, 0, 1);
            sprite.DrawScene(dc, draw, new PetScene(Activity, Time, PlayTime, RoamPose, PointerPose,
                FacingLeft, IsBeingDragged, spriteWalking, WalkDistance, horizontalTravel, weight, CatLook, RunPhase));
            return;
        }

        double progress = Activity == Play.Nap
            ? Math.Clamp(PlayTime / 0.45, 0, 1)
            : Math.Clamp(PlayTime / Math.Max(Activity.Duration(), 0.01), 0, 1);
        double beat = Math.Sin(PlayTime * 10);
        double reach = Math.Sin(progress * Math.PI);
        bool resting = Activity == Play.Nap;
        bool chewing = Activity == Play.Feed && progress is > 0.28 and < 0.78;
        bool walking = Walking || Activity == Play.Fetch;
        double wiggle = IsBeingDragged ? Math.Sin(Time * 23) : 0;
        double stride = IsBeingDragged ? 7 * wiggle : walking ? Math.Sin(Time * 10) * 4 : 0;
        double bounce = walking ? -Math.Abs(stride) : Math.Sin(Time * 3) * 1.5;
        var roam = Activity == Play.None && !IsBeingDragged ? RoamPose : default;
        double jump = roam.Trick == RoamTrick.Hop ? Math.Abs(Math.Sin(roam.Progress * Math.PI * 3)) : 0;
        double kick = roam.Trick == RoamTrick.Kick
            ? Math.Sin(Math.Clamp((roam.Progress - 0.05) / 0.5, 0, 1) * Math.PI) : 0;
        double eyeX = Math.Clamp(LookAt.X / 22, -4.5, 4.5) * (FacingLeft ? -1 : 1);
        double eyeY = Math.Clamp(LookAt.Y / 28, -2.2, 2.6);
        var (shift, lift, tilt, scale) = Activity switch
        {
            Play.Pat => (reach * -3, reach * 3, reach * -11, 1 - reach * 0.10),
            Play.Feed => (0.0, chewing ? -Math.Abs(beat) * 2 : -reach * 4, reach * 7, chewing ? 0.97 + beat * 0.026 : 1),
            Play.Fetch => (-reach * 24, -Math.Abs(beat) * 5, -beat * 6, 1.0),
            Play.Dance => (beat * 7, -Math.Abs(beat) * 11, beat * 15, 1.0),
            Play.Nap => (0.0, 2.0, -progress * 14, 1 - progress * (0.26 + Math.Sin(Time * 3) * 0.014)),
            Play.Wake => (0.0, -reach * 17, beat * 6 * reach, 1 + reach * 0.12),
            Play.Rub => (beat * reach * 4, -Math.Abs(beat) * 6, beat * reach * 10, 1 - reach * 0.06),
            Play.HighFive => (0.0, -reach * 8, reach * -8, 1.0),
            Play.Drink => (0.0, -reach * 3, reach * 5, 1.0),
            Play.Stretch => (0.0, -reach * 9, -reach * 5, 1 + reach * 0.17),
            Play.Newspaper => (0.0, -reach * 4, reach * 5, 1),
            Play.Umbrella => (0.0, -reach * 2, 0.0, 1),
            Play.None when PointerPose == PointerPose.Sniff =>
                (eyeX * 0.6, Math.Sin(Time * 12) * 1.6, eyeX * 1.9, 1.0),
            _ => (0.0, 0.0, 0.0, 1.0)
        };
        lift -= jump * 17 + kick * 6;
        tilt += jump * Math.Sin(roam.Progress * Math.Tau) * 7 - kick * 8;
        scale += jump * 0.09;
        if (IsBeingDragged)
        {
            shift += 5 * wiggle;
            tilt += 12 * wiggle;
            lift -= 4 + Math.Abs(wiggle) * 4;
        }
        draw.Oval(dc, 70, 108, IsBeingDragged ? 28 : 42, 6, "#33262541");

        if (FacingLeft) dc.PushTransform(new ScaleTransform(-1, 1, CanvasWidth / 2, 0));
        dc.PushTransform(new TranslateTransform(shift, bounce + lift));
        dc.PushTransform(new RotateTransform(tilt, 74, 91));
        dc.PushTransform(new ScaleTransform(1, scale, 74, 98));

        double wag = Activity is Play.Pat or Play.Rub ? Math.Sin(PlayTime * 25) * 25 : Math.Sin(Time * 5) * 12;
        var expression = IsBeingDragged ? PetExpression.Startled
            : resting ? PetExpression.Asleep
            : chewing ? PetExpression.Chewing
            : Activity is Play.Pat or Play.Dance or Play.Wake or Play.Rub or Play.HighFive or Play.Stretch ? PetExpression.Happy
            : Activity == Play.None && PointerPose == PointerPose.Sniff ? PetExpression.Sniffing
            : PetExpression.Neutral;
        double mouthMotion = expression switch
        {
            PetExpression.Startled => Math.Abs(wiggle),
            PetExpression.Chewing => Math.Abs(beat),
            PetExpression.Sniffing => Math.Sin(Time * 12),
            _ => 0
        };
        var gaze = Activity == Play.None ? new Vector(eyeX, eyeY) : default;
        bool blink = !IsBeingDragged && Activity == Play.None && Time % 4.7 > 4.55;
        VectorAppearance.DrawBody(dc, draw, new PetPose(stride, kick, wiggle, resting ? 1 : wag, expression,
            gaze, mouthMotion, Activity == Play.Pat, blink));
        dc.Pop();
        dc.Pop();
        dc.Pop();
        DrawPlay(dc, progress, reach);
        DrawRoamTrick(dc, roam);
        if (IsBeingDragged)
            draw.Shape(dc, "M12,66 L21,70 M10,78 L19,78 M120,53 L126,47 M122,63 L131,60",
                null, "#FFBE91", 2.2);
        if (Activity == Play.None && PointerPose == PointerPose.Paw)
        {
            var paw = OfferedVectorPaw;
            DrawPaw(dc, paw.X, paw.Y, -15);
        }
        if (FacingLeft) dc.Pop();
    }

    internal Point LedgeContact(double seconds)
    {
        double p = Math.Clamp(seconds / ClimbDuration, 0, 1);
        var pad = Appearance is CatAppearance ? TabbyMotion.Assets.Value.LedgePad(p)
            : new Point(87, 76 + 30 * p);
        return FacingLeft ? new Point(CanvasWidth - pad.X, pad.Y) : pad;
    }

    private void DrawPerch(DrawingContext dc, double seconds)
    {
        double p = Math.Clamp(seconds / ClimbDuration, 0, 1);
        dc.PushTransform(new ScaleTransform(FacingLeft ? -1 : 1, 1, CanvasWidth / 2, 0));
        if (InnerLedge)
        {
            dc.PushTransform(new TranslateTransform(0, LedgeContact(seconds).Y));
            draw.Shape(dc, "M31,1 Q65,-1 101,1 L99,4 Q64,6 33,4 Z", "#D9BA92", "#9F805F", 1);
            dc.Pop();
        }
        if (Appearance is CatAppearance)
        {
            var frame = p < 1 ? TabbyMotion.Assets.Value.Frame("Climb", p)
                : TabbyMotion.Assets.Value.Frame("Perch", (seconds - ClimbDuration) / 3.6, true);
            dc.DrawImage(frame, new Rect(0, 0, CanvasWidth, 122));
        }
        else
        {
            VectorAppearance.DrawBody(dc, draw, new PetPose(0, 4 * Math.Sin(Math.PI * p), 0,
                6 * Math.Sin(seconds * 3), PetExpression.Happy, default, 0, false, seconds % 4 > 3.8));
            if (p < 1) DrawPaw(dc, 87, 70 + 30 * p, -15);
        }
        dc.Pop();
    }

    internal void DrawBoxGuest(DrawingContext dc, double seconds, double tap, bool diving)
    {
        if (Appearance is ISpritePetAppearance sprite)
        {
            sprite.DrawScene(dc, draw, new PetScene(diving ? Play.Stretch : Play.HighFive, seconds,
                diving ? .7 : tap * .42, default, PointerPose.None, false, false, false, 0, 1, 0,
                new CatLook(new Vector(.24, -.18), new Vector(.4, -.24), 0)));
        }
        else
        {
            VectorAppearance.DrawBody(dc, draw, new PetPose(0, 0, 0, 2, PetExpression.Happy, default, 0, true, false));
            DrawPaw(dc, 94, 86 - 27 * tap, -21);
        }
    }

    private void DrawNoticePose(DrawingContext dc)
    {
        double seconds = Math.Max(0, Time - noticeSince.GetValueOrDefault());
        double t = Math.Clamp(seconds / 1.15, 0, 1);
        double glide = t * t * (3 - 2 * t);
        double raised = .34 * glide;
        Point paw;
        if (Appearance is ISpritePetAppearance sprite)
        {
            double ahead = FacingLeft ? -.62 : .62;
            var gaze = new Vector(ahead, -.35 - .5 * glide);
            var look = new CatLook(gaze, gaze, seconds % 4.3 is > 2.8 and < 2.94 ? 2 : 0);
            sprite.DrawScene(dc, draw, new PetScene(Play.HighFive, Time, raised * Play.HighFive.Duration(),
                default, PointerPose.None, FacingLeft, false, false, 0, 0, 0, look));
            paw = sprite.HighFiveContact(raised);
        }
        else
        {
            dc.PushTransform(new ScaleTransform(FacingLeft ? -1 : 1, 1, CanvasWidth / 2, 0));
            draw.Oval(dc, 70, 108, 38, 5, "#33262541");
            VectorAppearance.DrawBody(dc, draw, new PetPose(0, 0, 0, 4, PetExpression.Happy,
                default, 0, false, Time % 4.7 > 4.55));
            var (center, angle) = HighFivePaw(Math.Sin(raised * Math.PI));
            DrawPaw(dc, center.X, center.Y, angle);
            paw = VectorContact(raised);
            dc.Pop();
        }
        dc.PushTransform(new ScaleTransform(FacingLeft ? -1 : 1, 1, CanvasWidth / 2, 0));
        DrawBalloon(dc, paw, seconds, glide);
        dc.Pop();
    }

    private static readonly Geometry BalloonOutline = Geometry.Parse(
        "M0,13 C-4,12 -12,5 -12,-4 C-12,-11 -7,-15 0,-15 C7,-15 12,-10 12,-4 C12,4 6,11 0,13 Z");
    private static readonly RadialGradientBrush BalloonColor = CreateBalloonColor();
    private static readonly Pen BalloonString = new(Brushes.SlateGray, 1.1);

    private static RadialGradientBrush CreateBalloonColor()
    {
        var brush = new RadialGradientBrush
        {
            GradientOrigin = new Point(.30, .24), Center = new Point(.40, .37), RadiusX = .72, RadiusY = .72
        };
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 164, 145), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(249, 94, 92), .53));
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(193, 52, 75), 1));
        brush.Freeze();
        return brush;
    }

    private void DrawBalloon(DrawingContext dc, Point paw, double seconds, double raised)
    {
        double sway = Math.Sin(seconds * 1.9);
        double x = Math.Clamp(paw.X + 24 + 3.2 * sway, 111, CanvasWidth - 14);
        double y = Math.Max(17, paw.Y - 42 - 8 * raised + 1.7 * Math.Cos(seconds * 2.3));
        var knot = new Point(x, y + 15);
        var stringPath = new StreamGeometry();
        using (var path = stringPath.Open())
        {
            path.BeginFigure(paw, false, false);
            path.BezierTo(paw + new Vector(9, -5), knot + new Vector(-2 + 3 * sway, 14), knot, true, false);
        }
        dc.DrawGeometry(null, BalloonString, stringPath);
        // Rotate around the knot so the string stays fastened while the balloon sways.
        dc.PushTransform(new RotateTransform(5 * sway, knot.X, knot.Y));
        dc.PushTransform(new TranslateTransform(x, y));
        draw.Shape(dc, "M0,11 L-2,16 Q0,17 2,16 Z", "#CA495B");
        dc.DrawGeometry(BalloonColor, null, BalloonOutline);
        draw.Shape(dc, "M-8,-5 Q-8,-10 -4,-11", null, "#DFFFF3E9", 1.9);
        dc.Pop();
        dc.Pop();
    }

    private void DrawRoamTrick(DrawingContext dc, RoamPose pose)
    {
        switch (pose.Trick)
        {
            case RoamTrick.Dribble:
                double beat = Math.Abs(Math.Sin(pose.Progress * Math.PI * 4));
                DrawPaw(dc, 111, 68 + (1 - beat) * 10, -25);
                draw.Oval(dc, 122, 105, 9 - beat * 3, 2, "#3D282744");
                DrawBall(dc, 122, 97 - beat * 30, "#FFA26E");
                break;
            case RoamTrick.Kick:
                double flight = Math.Clamp((pose.Progress - 0.3) / 0.6, 0, 1);
                dc.PushOpacity(1 - Math.Clamp((pose.Progress - 0.76) / 0.22, 0, 1));
                DrawBall(dc, 108 + flight * 24, 95 - Math.Sin(flight * Math.PI) * 31, "#B9F5D8");
                dc.Pop();
                break;
        }
    }

    private void DrawBall(DrawingContext dc, double x, double y, string color)
    {
        dc.PushTransform(new TranslateTransform(x, y));
        draw.Oval(dc, 0, 0, 8, 8, color, Ink, 1.7);
        draw.Shape(dc, "M-7,1 Q-1,-3 7,0 M-2,-7 Q3,-1 2,7", null, Ink, 1.1);
        dc.Pop();
    }

    private void DrawPlay(DrawingContext dc, double progress, double reach)
    {
        switch (Activity)
        {
            case Play.Pat:
                Heart(dc, 18 - progress * 10, 48 - progress * 35, 0.64, reach);
                Heart(dc, 78, 28 - progress * 23, 0.60, reach);
                break;
            case Play.Rub:
                Heart(dc, 27 - progress * 14, 44 - progress * 32, 0.72, reach);
                Heart(dc, 93 + progress * 16, 39 - progress * 32, 0.67, reach);
                Heart(dc, 68, 27 - progress * 24, 0.58, reach);
                break;
            case Play.HighFive:
                var (paw, angle) = HighFivePaw(reach);
                DrawPaw(dc, paw.X, paw.Y, angle);
                dc.PushOpacity(reach);
                draw.Shape(dc, "M122,27 L125,34 L132,37 L125,40 L122,47 L119,40 L112,37 L119,34 Z", "#FFD398");
                draw.Oval(dc, 103, 26, 2, 2, Mint);
                dc.Pop();
                break;
            case Play.Feed when progress < 0.32:
                double flight = progress / 0.32;
                dc.PushTransform(new TranslateTransform(124 - flight * 47, 104 - flight * 29 - Math.Sin(flight * Math.PI) * 28));
                dc.PushTransform(new RotateTransform(-75 + flight * 235));
                draw.Shape(dc, "M-5,-7 Q0,-11 5,-7 Q8,-3 0,12 Q-2,14 -6,0 Z", "#FFA754", Ink, 1.4);
                draw.Shape(dc, "M0,-8 Q-8,-10 -6,-16 Q-1,-17 1,-10 Q2,-19 6,-17 Q8,-11 2,-8 Z", Mint, Ink, 1.2);
                draw.Shape(dc, "M-4,-1 L0,1 M1,4 L3,3", null, "#D77543", 1.3);
                dc.Pop();
                dc.Pop();
                break;
            case Play.Feed when progress < 0.78:
                double chew = (progress - 0.32) / 0.46;
                dc.PushOpacity(1 - chew);
                draw.Oval(dc, 70 - chew * 14, 76 + chew * 5, 2.1, 2.1, Peach);
                draw.Oval(dc, 83 + chew * 16, 73 - chew * 6, 2.5, 2.5, "#FFC185");
                draw.Oval(dc, 85 + chew * 12, 80 + chew * 11, 1.8, 1.8, Peach);
                dc.Pop();
                break;
            case Play.Feed:
                double full = (progress - 0.78) / 0.22;
                Heart(dc, 79, 33 - full * 16, 0.65, Math.Sin(full * Math.PI));
                break;
            case Play.Fetch:
                double outbound = Math.Min(progress / 0.42, 1);
                double back = Math.Clamp((progress - 0.57) / 0.43, 0, 1);
                double x = 104 - 84 * outbound + 55 * back;
                double y = 99 - Math.Sin(Math.PI * outbound) * 36 - back * 18;
                draw.Oval(dc, x, y, 7.5, 7.5, "#A4E7FF", Ink, 1.7);
                draw.Oval(dc, x - 2.2, y - 2.5, 2.5, 1.6, "#EAFCFF");
                break;
            case Play.Dance:
                DrawNote(dc, 21, 46 - (PlayTime * 20 % 30), Purple);
                DrawNote(dc, 103, 30 - ((PlayTime + 0.5) * 16 % 24), Mint);
                break;
            case Play.Nap:
                DrawSleepMark(dc, 103, 38 - (PlayTime * 6 % 16), 1);
                DrawSleepMark(dc, 120, 18 - ((PlayTime + 0.5) * 4 % 10), 0.7);
                break;
            case Play.Wake:
                Heart(dc, 77, 30 - progress * 20, 0.55, reach);
                break;
            case Play.Drink:
                double cupY = 83 - reach * 16;
                DrawPaw(dc, 96, cupY + 4, -20);
                dc.PushTransform(new TranslateTransform(112 - reach * 15, cupY));
                dc.PushTransform(new RotateTransform(-reach * 15));
                draw.Shape(dc, "M-10,-10 L-7,9 Q0,13 8,9 L10,-10 Z", "#B9EFFF", Ink, 1.7);
                draw.Shape(dc, "M-7,1 Q-1,-3 7,0 L6,8 Q0,11 -6,8 Z", "#68C9F0");
                draw.Oval(dc, 0, -10, 10, 2.8, "#E4FAFF", Ink, 1.5);
                dc.Pop();
                dc.Pop();
                break;
            case Play.Stretch:
                DrawPaw(dc, 45 - reach * 22, 83 - reach * 38, -20 - reach * 35);
                DrawPaw(dc, 99 + reach * 19, 83 - reach * 39, 25 + reach * 34);
                dc.PushOpacity(reach);
                draw.Shape(dc, "M18,28 L20,18 M12,34 L5,30 M121,28 L127,19 M126,34 L134,31",
                    null, "#FFD398", 2);
                dc.Pop();
                break;
            case Play.Newspaper:
                dc.PushTransform(new TranslateTransform(106 - reach * 11, 83 - reach * 8));
                dc.PushTransform(new RotateTransform(15 - reach * 28));
                draw.Shape(dc, "M-15,-11 L10,-11 Q15,-11 15,-6 L15,11 L-10,11 Q-15,11 -15,6 Z", "#FFF1D9", Ink, 1.8);
                draw.Shape(dc, "M-10,-6 L9,-6 M-10,-1 L-3,-1 M2,-1 L9,-1 M-10,4 L-3,4 M2,4 L9,4", null, "#786D91", 1.5);
                dc.Pop();
                dc.Pop();
                break;
            case Play.Umbrella:
                dc.PushOpacity(Math.Clamp(reach * 2.6, 0, 1));
                draw.Shape(dc, "M76,27 L76,76 Q76,86 85,86 Q92,86 92,78", null, Ink, 2.2);
                draw.Shape(dc, "M28,29 C35,12 51,4 76,4 C101,4 117,12 124,29 Q111,22 100,29 Q88,22 76,29 Q64,22 52,29 Q40,22 28,29 Z",
                    "#A6E9EE", Ink, 2.1);
                draw.Shape(dc, "M52,28 Q57,12 76,4 Q95,12 100,28", null, "#4A8099", 1.5);
                dc.Pop();
                break;
        }
    }

    internal Play ClickAction(Point local, double scale)
    {
        if (Activity == Play.Nap) return Play.Wake;
        if (HoldingNotice || Activity == Play.HighFive) return Play.None;
        Point pad = HighFiveContact(0);
        bool offered = PointerPose == PointerPose.Paw;
        if (offered && Appearance is VectorPetAppearance)
        {
            pad = VectorPad(OfferedVectorPaw, -15);
            if (FacingLeft) pad.X = CanvasWidth - pad.X;
        }
        if (Appearance is CatAppearance && !offered)
        {
            pad = TabbyMotion.Assets.Value.Paw(0);
            if (FacingLeft) pad.X = CanvasWidth - pad.X;
        }
        if (Activity is (Play.None or Play.Pat or Play.Rub) && (offered || Appearance is CatAppearance)
            && CatPointer.HitsPaw(local, pad, scale))
            return Play.HighFive;
        return OnHead(local) ? Play.Pat : Play.None;
    }

    internal bool CanRub(Point local) =>
        Activity == Play.None && !HoldingNotice && !IsBeingDragged && OnHead(local);

    private bool OnHead(Point local)
    {
        double x = FacingLeft ? CanvasWidth - local.X : local.X;
        bool cat = Appearance is CatAppearance;
        double dx = (x - (cat ? 81 : 75)) / 30, dy = (local.Y - (cat ? 44 : 57)) / 24;
        return dx * dx + dy * dy <= 1;
    }

    internal Point HighFiveContact(double elapsed)
    {
        double progress = Math.Clamp(elapsed / Play.HighFive.Duration(), 0, 1);
        var pad = Appearance is ISpritePetAppearance sprite ? sprite.HighFiveContact(progress) : VectorContact(progress);
        return FacingLeft ? new Point(CanvasWidth - pad.X, pad.Y) : pad;
    }

    private VectorPetAppearance VectorAppearance => (VectorPetAppearance)Appearance;
    private Point OfferedVectorPaw => VectorAppearance.RaisedPawOrigin + new Vector(-1, -5 + Math.Sin(Time * 7) * 3);

    private Point VectorContact(double progress)
    {
        var (paw, angle) = HighFivePaw(Math.Sin(progress * Math.PI));
        return VectorPad(paw, angle);
    }

    private Point VectorPad(Point paw, double angle)
    {
        var rotation = Matrix.Identity;
        rotation.Rotate(angle);
        return paw + rotation.Transform(VectorAppearance.PawPad);
    }

    private (Point Center, double Angle) HighFivePaw(double reach) =>
        (VectorAppearance.RaisedPawOrigin + new Vector(reach * 9, -reach * 36), -15 - reach * 19);

    private void DrawPaw(DrawingContext dc, double x, double y, double rotation)
    {
        dc.PushTransform(new TranslateTransform(x, y));
        dc.PushTransform(new RotateTransform(rotation));
        VectorAppearance.DrawPaw(dc, draw);
        dc.Pop();
        dc.Pop();
    }

    private void Heart(DrawingContext dc, double x, double y, double scale, double opacity)
    {
        dc.PushTransform(new TranslateTransform(x, y));
        dc.PushTransform(new ScaleTransform(scale, scale));
        dc.PushOpacity(opacity);
        draw.Shape(dc, "M0,12 C-19,-1 -9,-12 0,-6 C9,-12 19,-1 0,12 Z", "#FFAAA8", Ink, 1.5);
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    private void DrawNote(DrawingContext dc, double x, double y, string color)
    {
        dc.PushTransform(new TranslateTransform(x, y));
        draw.Shape(dc, "M2,5 L2,-10 Q8,-12 9,-6", null, color, 2.5);
        draw.Oval(dc, -1, 5, 4, 2.6, color);
        dc.Pop();
    }

    private void DrawSleepMark(DrawingContext dc, double x, double y, double scale)
    {
        dc.PushTransform(new TranslateTransform(x, y));
        dc.PushTransform(new ScaleTransform(scale, scale));
        draw.Shape(dc, "M-5,-5 L5,-5 L-5,5 L5,5", null, "#DFD0FF", 2.2);
        dc.Pop();
        dc.Pop();
    }
}
