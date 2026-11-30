using System;

namespace XunXun;

enum CatLeg { NearHind, NearFore, FarHind, FarFore }

readonly record struct CatStep(double Offset, double Lift);

static class CatGait
{
    public const double CycleDistance = 42;
    public const double StanceFraction = 0.72;

    public static CatStep Step(double distance, CatLeg leg)
    {
        // Same-side hind and fore contacts are a quarter cycle apart.
        double phase = distance / CycleDistance - (int)leg / 4.0;
        phase -= Math.Floor(phase);
        double halfStance = CycleDistance * StanceFraction / 2;
        if (phase < StanceFraction)
            return new CatStep(halfStance - phase * CycleDistance, 0);

        double swing = (phase - StanceFraction) / (1 - StanceFraction);
        double forward = swing * swing * (3 - 2 * swing);
        return new CatStep(halfStance * (2 * forward - 1), 9 * Math.Sin(swing * Math.PI));
    }
}
