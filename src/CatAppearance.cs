using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XunXun;

sealed class CatAppearance() : PetAppearance("ginger-cat", "橘猫"), ISpritePetAppearance
{
    private enum Cel
    {
        Stand, Sit, Sniff, Rub, Paw, Jump, Stalk, Bat, Kick, Drag, Sleep, Wake, Stretch, Feed, Drink,
        Paper, UmbrellaLook, UmbrellaRest, Walk0, Walk1, Walk2, Walk3, Walk4, Walk5, Walk6, Walk7,
        PawOffer, DrinkPause, PaperStep, Gather
    }

    private readonly record struct Cue(double At, Cel Cel);
    private readonly record struct Sample(Cel From, Cel To, double Mix)
    {
        public Sample(Cel cel) : this(cel, cel, 0) { }

        public Cel Visible => Mix >= .5 ? To : From;

        public double Amount(Cel cel) => From == To ? (From == cel ? 1 : 0)
            : From == cel ? 1 - Mix : To == cel ? Mix : 0;
    }

    private static readonly Lazy<BitmapSource[]> Atlas = new(LoadAtlas);
    private const double LegTop = 76;
    private static readonly Point PawDown = new(99, 69);
    private static readonly Point PawUp = new(98, 64);
    private static readonly RectangleGeometry WalkTop = Clip(new Rect(-12, 0, 160, LegTop));
    private static readonly RectangleGeometry WalkLegs = Clip(new Rect(-12, LegTop, 160, 122 - LegTop));
    private static readonly Cue[] HighFive = [new(0, Cel.PawOffer), new(.22, Cel.PawOffer), new(.37, Cel.Paw),
        new(.72, Cel.Paw), new(.93, Cel.PawOffer), new(1, Cel.PawOffer)];
    private static readonly Cue[] Jump = [new(0, Cel.Stand), new(.16, Cel.Gather), new(.23, Cel.Jump),
        new(.72, Cel.Jump), new(.79, Cel.Gather), new(1, Cel.Stand)];
    private static readonly Cue[] Sleep = [new(0, Cel.Stand), new(.22, Cel.Sit), new(.50, Cel.Wake),
        new(.91, Cel.Sleep), new(1, Cel.Sleep)];
    private static readonly Cue[] Bat = [new(0, Cel.Stalk), new(.35, Cel.Bat), new(.57, Cel.Stalk),
        new(.80, Cel.Bat), new(1, Cel.Stand)];
    private static readonly Cue[] Kick = [new(0, Cel.Stalk), new(.28, Cel.Kick),
        new(.82, Cel.Kick), new(1, Cel.Stand)];

    private static readonly Dictionary<Play, Cue[]> Clips = new()
    {
        [Play.Pat] = [new(0, Cel.Stand), new(.23, Cel.Rub), new(.76, Cel.Rub), new(1, Cel.Stand)],
        [Play.Rub] = [new(0, Cel.Stand), new(.21, Cel.Rub), new(.84, Cel.Rub), new(1, Cel.Stand)],
        [Play.Feed] = [new(0, Cel.Stand), new(.20, Cel.Sniff), new(.38, Cel.Feed), new(.83, Cel.Feed), new(1, Cel.Stand)],
        [Play.Fetch] = [new(0, Cel.Stalk), new(.31, Cel.Stalk), new(.37, Cel.Jump), new(.62, Cel.Bat),
            new(.79, Cel.Bat), new(1, Cel.Stand)],
        [Play.Wake] = [new(0, Cel.Sleep), new(.31, Cel.Wake), new(.67, Cel.Stretch), new(1, Cel.Stand)],
        [Play.Drink] = [new(0, Cel.Stand), new(.18, Cel.Sniff), new(.31, Cel.Drink), new(.86, Cel.Drink),
            new(1, Cel.Stand)],
        [Play.Stretch] = [new(0, Cel.Stand), new(.22, Cel.Wake), new(.42, Cel.Stretch),
            new(.84, Cel.Stretch), new(1, Cel.Stand)],
        [Play.Newspaper] = [new(0, Cel.Stand), new(.20, Cel.Sniff), new(.39, Cel.Paper),
            new(.86, Cel.Paper), new(1, Cel.Stand)],
        [Play.Umbrella] = [new(0, Cel.Stand), new(.18, Cel.UmbrellaLook), new(.50, Cel.UmbrellaLook),
            new(.68, Cel.UmbrellaRest), new(.88, Cel.UmbrellaRest), new(1, Cel.Stand)]
    };

    public Point HighFiveContact(double progress)
    {
        double raised = At(HighFive, progress).Amount(Cel.Paw);
        return PawDown + (PawUp - PawDown) * raised;
    }

    public void DrawScene(DrawingContext dc, PetDrawing draw, PetScene state)
    {
        var (sample, lift, tilt) = Scene(state);
        if (state.FacingLeft) dc.PushTransform(new ScaleTransform(-1, 1, PetArt.CanvasWidth / 2, 0));

        double air = Math.Clamp(-lift / 32, 0, 1);
        if (!state.Dragging)
            draw.Oval(dc, 67, 107, 43 - 16 * air, 4 - 1.5 * air, "#26262541");

        if (state.Activity == Play.Fetch && sample.Amount(Cel.Jump) > 0)
        {
            dc.PushOpacity(sample.Amount(Cel.Jump));
            draw.Oval(dc, 113, 101, 6.2, 6.2, "#9650AF", "#653483", 1);
            draw.Oval(dc, 111, 99, 1.7, 1.35, "#DDA7E8");
            dc.Pop();
        }

        dc.PushTransform(new TranslateTransform(0, lift));
        if (tilt != 0) dc.PushTransform(new RotateTransform(tilt, 68, state.Dragging ? 65 : 106));
        double breath = sample.Amount(Cel.Sleep) * Math.Sin(state.Time * 2.9) * .022
            + sample.Amount(Cel.Stand) * Math.Sin(state.Time * 2.7) * .008
            + sample.Amount(Cel.Rub) * Math.Sin(state.PlayTime * 11) * .02
            + sample.Amount(Cel.Drink) * Math.Sin(state.PlayTime * 11) * .006;
        if (breath != 0) dc.PushTransform(new ScaleTransform(1, 1 + breath, 68, 107));

        var cel = sample.Visible;
        if (cel is >= Cel.Walk0 and <= Cel.Walk7)
        {
            double distance = state.Walking
                ? state.WalkDistance
                : CatGait.RestAt(state.WalkDistance) * CatGait.StepDistance;
            DrawWalk(dc, cel, CatGait.At(distance), state.HorizontalTravel);
        }
        else
            DrawCel(dc, cel);

        if (breath != 0) dc.Pop();
        if (tilt != 0) dc.Pop();
        dc.Pop();
        DrawReaction(dc, draw, state);
        if (state.FacingLeft) dc.Pop();
    }

    private static (Sample Pose, double Lift, double Tilt) Scene(PetScene state)
    {
        if (state.Dragging)
            return (new(Cel.Drag), -5 - Math.Abs(Math.Sin(state.Time * 13)) * 4, Math.Sin(state.Time * 17) * 8);
        if (state.Activity == Play.Nap)
            return (At(Sleep, Math.Clamp(state.PlayTime / .76, 0, 1)), 0, 0);

        if (state.Activity != Play.None)
        {
            double progress = Math.Clamp(state.PlayTime / state.Activity.Duration(), 0, 1);
            if (state.Activity == Play.HighFive) return (At(HighFive, progress), 0, 0);
            if (state.Activity == Play.Dance)
                return Leap(progress * 3 % 1, 17);
            if (Clips.TryGetValue(state.Activity, out var clip))
            {
                var sample = At(clip, progress);
                if (state.Activity == Play.Drink && sample.Amount(Cel.Drink) == 1)
                    sample = Alternate(Cel.Drink, Cel.DrinkPause, state.PlayTime, .36);
                if (state.Activity == Play.Newspaper && sample.Amount(Cel.Paper) == 1)
                    sample = Alternate(Cel.Paper, Cel.PaperStep, state.PlayTime, .51);
                double flight = state.Activity == Play.Fetch ? Flight(progress, .31, .63, 16) * sample.Amount(Cel.Jump) : 0;
                return (sample, flight, 0);
            }
        }

        switch (state.Roam.Trick)
        {
            case RoamTrick.Hop:
                return Leap(state.Roam.Progress * 2 % 1, 14);
            case RoamTrick.Dribble:
                return (At(Bat, state.Roam.Progress), 0, 0);
            case RoamTrick.Kick:
                return (At(Kick, state.Roam.Progress), 0, 0);
        }

        if (state.Walking)
        {
            int index = CatGait.At(state.WalkDistance).Index;
            return (new((Cel)((int)Cel.Walk0 + index)), 0, 0);
        }
        return (new(state.Pointer switch
        {
            PointerPose.Sniff => Cel.Sniff,
            PointerPose.Paw => Cel.PawOffer,
            _ => state.WalkDistance > 0 ? (Cel)((int)Cel.Walk0 + CatGait.RestAt(state.WalkDistance)) : Cel.Stand
        }), 0, 0);
    }

    private static (Sample, double, double) Leap(double progress, double height)
    {
        var sample = At(Jump, progress);
        return (sample, Flight(progress, .18, .77, height) * sample.Amount(Cel.Jump), 0);
    }

    private static Sample Alternate(Cel first, Cel second, double elapsed, double period)
    {
        double phase = elapsed % period / period;
        double blend = Math.Clamp(1 - Math.Abs(phase - .5) * 4, 0, 1);
        return new(first, second, blend);
    }

    private static double Flight(double progress, double start, double end, double height)
    {
        double t = Math.Clamp((progress - start) / (end - start), 0, 1);
        return -4 * height * t * (1 - t);
    }

    private static Sample At(Cue[] cues, double progress)
    {
        for (int i = 1; i < cues.Length; i++)
        {
            if (progress >= cues[i].At) continue;
            var from = cues[i - 1];
            var to = cues[i];
            if (from.Cel == to.Cel) return new(from.Cel);
            double span = Math.Min(.075, to.At - from.At);
            double t = Math.Clamp(1 - (to.At - progress) / span, 0, 1);
            return new(from.Cel, to.Cel, t * t * (3 - 2 * t));
        }
        return new(cues[^1].Cel);
    }

    private static void DrawWalk(DrawingContext dc, Cel cel, CatStepFrame step, double horizontalTravel)
    {
        double shear = step.FootShift(horizontalTravel) / (CatGait.GroundY - LegTop);
        if (Math.Abs(shear) < 0.0001)
        {
            DrawCel(dc, cel);
            return;
        }

        // Keep the torso traveling with the window. The lower pose flexes around its planted paw.
        dc.PushClip(WalkTop);
        DrawCel(dc, cel);
        dc.Pop();
        dc.PushClip(WalkLegs);
        dc.PushTransform(new MatrixTransform(new Matrix(1, 0, shear, 1, -LegTop * shear, 0)));
        DrawCel(dc, cel);
        dc.Pop();
        dc.Pop();
    }

    private static RectangleGeometry Clip(Rect bounds)
    {
        var clip = new RectangleGeometry(bounds);
        clip.Freeze();
        return clip;
    }

    private static void DrawReaction(DrawingContext dc, PetDrawing draw, PetScene state)
    {
        if (state.Dragging)
        {
            double drop = Math.Sin(state.Time * 11) * 2;
            dc.PushTransform(new TranslateTransform(108, 27 + drop));
            draw.Shape(dc, "M0,-6 Q7,1 5,6 Q1,10 -3,6 Q-6,3 0,-6 Z", "#8FE5F4", "#4B89B8", 1.25);
            draw.Oval(dc, -.8, 2, 1.25, 2, "#E4FAFF");
            dc.Pop();
            draw.Shape(dc, "M22,26 L16,20 M19,35 L12,34", null, "#FFD18A", 1.8);
            return;
        }
        if (state.Activity is not (Play.Pat or Play.Rub)) return;
        Heart(dc, draw, 29, state.PlayTime - .10, .92);
        Heart(dc, draw, 108, state.PlayTime - .30, .72);
        if (state.Activity == Play.Rub)
            Heart(dc, draw, 35, state.PlayTime - .63, .67);
    }

    private static void Heart(DrawingContext dc, PetDrawing draw, double x, double elapsed, double size)
    {
        double p = elapsed / .65;
        if (p is <= 0 or >= 1) return;
        dc.PushTransform(new TranslateTransform(x, 34 - p * 25));
        dc.PushTransform(new ScaleTransform(size, size));
        dc.PushOpacity(Math.Min(1, Math.Sin(p * Math.PI) * 1.8));
        draw.Shape(dc, "M0,8 C-13,-1 -6,-8 0,-4 C6,-8 13,-1 0,8 Z", "#FF8FAB", "#B74874", 1);
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    private static void DrawCel(DrawingContext dc, Cel cel)
    {
        double x = cel switch
        {
            Cel.UmbrellaLook => 6.3,
            Cel.UmbrellaRest => -10,
            _ => 0
        };
        dc.DrawImage(Atlas.Value[(int)cel], new Rect(x, 0, PetArt.CanvasWidth, 122));
    }

    private static BitmapSource[] LoadAtlas()
    {
        const int columns = 6, width = 272, height = 244;
        var sheet = new BitmapImage(new Uri("pack://application:,,,/Assets/cat-atlas.png"));
        sheet.Freeze();
        var frames = new BitmapSource[Enum.GetValues<Cel>().Length];
        for (int i = 0; i < frames.Length; i++)
        {
            var frame = new CroppedBitmap(sheet, new Int32Rect(i % columns * width, i / columns * height, width, height));
            frame.Freeze();
            frames[i] = frame;
        }
        return frames;
    }
}
