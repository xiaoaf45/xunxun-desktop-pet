using System;

namespace XunXun;

enum CatLeg { NearHind, NearFore, FarHind, FarFore }

readonly record struct CatFoot(double Forward, double Lift)
{
    public bool Planted => Lift == 0;
}

static class CatGait
{
    public const double Stride = 34;
    public const double Support = .72;

    public static CatFoot FootAt(double distance, CatLeg leg)
    {
        double phase = distance / Stride - (int)leg / 4d;
        phase -= Math.Floor(phase);
        double reach = Support * Stride / 2;
        if (phase < Support)
            return new(reach - phase * Stride, 0);

        double swing = (phase - Support) / (1 - Support);
        double lift = Math.Sin(swing * Math.PI);
        double advance = swing * swing * (3 - 2 * swing);
        return new(reach * (2 * advance - 1), 6.5 * lift * lift);
    }
}
