using static System.Math;

namespace Hairpin;

/// <summary>
/// Arcade physics, the same for people and networks. The one rule that makes it
/// a driving problem: grip limits how hard you can turn at speed, so a hairpin
/// has to be braked for.
/// </summary>
public sealed class Car
{
    public const int Hz = 60;
    const double Dt = 1.0 / Hz;
    const double Power = 260, Brakes = 560, Drag = 0.55, Grip = 640, MaxTurn = 3.6;

    public double X { get; private set; }
    public double Y { get; private set; }
    public double Heading { get; private set; }
    public double Speed { get; private set; }

    /// <summary>Centreline samples covered since the start; goes down when driving backwards.</summary>
    public int Progress { get; private set; }

    /// <summary>How far the car is from the middle of its own piece of road.</summary>
    public double Offset { get; private set; }

    public bool OnRoad => Offset <= Track.HalfRoad;

    readonly Track track;
    int index;

    /// <param name="lane">Sideways offset on the start line.</param>
    public Car(Track track, double lane = 0)
    {
        this.track = track;
        Place(0, lane);
    }

    public void Step(double steer, double throttle)
    {
        steer = Clamp(steer, -1, 1);
        throttle = Clamp(throttle, -1, 1);
        Speed += (throttle > 0 ? throttle * Power : throttle * Brakes) * Dt;
        Speed = Max(0, Speed - Speed * Drag * Dt);
        Heading += steer * Min(MaxTurn, Grip / Max(Speed, 1)) * Min(1, Speed / 60) * Dt;
        X += Cos(Heading) * Speed * Dt;
        Y += Sin(Heading) * Speed * Dt;
        Progress += track.Follow(X, Y, ref index, out double offset);
        Offset = offset;
    }

    /// <summary>For people: grass is slow, and wandering off puts you back on the road.</summary>
    public void Forgive()
    {
        if (OnRoad) return;
        if (Offset > 3 * Track.HalfRoad) Place(index, 0);
        else if (Speed > 80) Speed -= Speed * 3 * Dt;
    }

    void Place(int at, double lane)
    {
        index = at;
        Heading = track.Heading(at);
        X = track.X[at] - Sin(Heading) * lane;
        Y = track.Y[at] + Cos(Heading) * lane;
        Speed = 0;
        Offset = Abs(lane);
    }
}
