using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace XunXun;

enum PetExpression { Neutral, Happy, Asleep, Chewing, Startled, Sniffing }

readonly record struct PetPose(double Stride, double Kick, double Wiggle, double TailAngle,
    PetExpression Expression, Vector Gaze, double MouthMotion, bool Blush, bool Blink);

readonly record struct PetScene(Play Activity, double Time, double PlayTime, RoamPose Roam, PointerPose Pointer,
    bool FacingLeft, bool Dragging, bool Walking, double WalkDistance, double HorizontalTravel, double GaitAmount, CatLook Look = default, double RunPhase = -1);

abstract class PetAppearance(string id, string name)
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    public virtual double LoungeSettleSeconds => 2.8;
}

abstract class VectorPetAppearance(string id, string name) : PetAppearance(id, name)
{
    // Draw in the shared 136 × 122 space. PawPad is relative to the paw's drawing origin.
    public virtual Point RaisedPawOrigin => new(107, 84);
    public virtual Vector PawPad => new(1, 6);
    public abstract void DrawBody(DrawingContext dc, PetDrawing draw, PetPose pose);
    public abstract void DrawPaw(DrawingContext dc, PetDrawing draw);
}

interface ISpritePetAppearance
{
    void DrawScene(DrawingContext dc, PetDrawing draw, PetScene state);
    Point HighFiveContact(double progress);
}

static class PetAppearances
{
    public static PetAppearance Default { get; } = new CatAppearance();
    public static IReadOnlyList<PetAppearance> BuiltIn { get; } = [Default, new CourierAppearance()];

    public static PetAppearance Find(string? id) =>
        BuiltIn.FirstOrDefault(appearance => string.Equals(appearance.Id, id, StringComparison.Ordinal)) ?? Default;
}

sealed record PetAppearancePreferences(string? Id)
{
    public static PetAppearance Load(string file) => PetAppearances.Find(LocalState.Read<PetAppearancePreferences>(file)?.Id);

    public static void Save(string file, PetAppearance appearance) => LocalState.Write(file, new PetAppearancePreferences(appearance.Id));
}
