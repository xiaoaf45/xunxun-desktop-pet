namespace XunXun;

static class CatGait
{
    public const int FrameCount = 8;
    public const double CycleDistance = 48;

    // One sprite cycle per traveled distance in the unscaled drawing space.
    public static int Frame(double distance) => (int)(distance % CycleDistance * FrameCount / CycleDistance);
}
