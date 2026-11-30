using System;
using System.Windows;

namespace XunXun;

sealed class CatPace
{
    internal static readonly DesktopRoam.Pace Route = new(36, 68, 35);
    internal static readonly DesktopRoam.Pace Chase = new(36, 138, 105);
    private const double Acceleration = 170;
    private const double TurnPause = .11;
    private bool? turn;
    private double turnRemaining;
    private double speed;

    public Vector Step(Vector desired, double frame, double scale, ref bool facingLeft)
    {
        if (frame <= 0) return default;
        double distance = desired.Length;
        if (distance < .001)
        {
            Stop();
            return default;
        }

        bool side = desired.X < 0;
        if (Math.Abs(desired.X) >= .40 * distance && side != facingLeft)
        {
            if (turn != side)
            {
                turn = side;
                turnRemaining = TurnPause;
            }
            speed = 0;
            turnRemaining -= frame;
            if (turnRemaining <= 0) facingLeft = side;
            return default;
        }

        turn = null;
        speed = Math.Min(speed + Acceleration * frame, distance / frame);
        return desired * Math.Min(1, speed * scale * frame / distance);
    }

    public void Stop()
    {
        speed = 0;
        turn = null;
    }
}
