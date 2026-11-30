namespace XunXun;

readonly record struct CatStepFrame(int Index, double Origin, double Travel)
{
    public double FootShift(double horizontalTravel) => (Origin - Travel) * horizontalTravel;
}

static class CatGait
{
    public const int FrameCount = 8;
    public const double CycleDistance = 38.5;
    public const double StepDistance = CycleDistance / FrameCount;
    public const double GroundY = 106;

    // The supporting paw's x coordinate in each pair of consecutive cels.
    internal static readonly (double Current, double Next)[] Contact =
        [(95.5, 91.25), (91.25, 88.5), (88.5, 82.75), (82.75, 72.75),
         (72.75, 73.25), (52, 48), (86.25, 78.5), (78.5, 74)];
    private static readonly double[] Origins = Register();

    public static CatStepFrame At(double distance)
    {
        double phase = distance % CycleDistance;
        int index = (int)(phase / StepDistance);
        return new(index, Origins[index], phase - index * StepDistance);
    }

    // Cels 0 and 4 are the two supported poses in the walk cycle.
    public static int RestAt(double distance)
    {
        double phase = distance % CycleDistance / CycleDistance;
        return phase is >= .25 and < .75 ? FrameCount / 2 : 0;
    }

    private static double[] Register()
    {
        var origins = new double[FrameCount];
        for (int i = 1; i < origins.Length; i++)
            origins[i] = origins[i - 1] + (Contact[i - 1].Current - Contact[i - 1].Next) - StepDistance;
        return origins;
    }
}
