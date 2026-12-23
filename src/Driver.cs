using static System.Math;

namespace Hairpin;

/// <summary>A network with its hands on a wheel: seven distances and a speed in, steering and throttle out.</summary>
public sealed class Driver(Track track, double[] genes)
{
    public const int Inputs = 8, Hidden = 8, Outputs = 2;
    public static readonly int Genes = Network.GeneCount(Inputs, Hidden, Outputs);

    const double Range = 260;
    static readonly double[] Sensors = [-PI / 2, -PI / 4, -PI / 9, 0, PI / 9, PI / 4, PI / 2];

    public Car Car { get; } = new(track);
    public Network Brain { get; } = new(Inputs, Hidden, Outputs, genes);

    public void Step()
    {
        for (int i = 0; i < Sensors.Length; i++)
            Brain.Input[i] = track.Look(Car.X, Car.Y, Car.Heading + Sensors[i], Range);
        Brain.Input[^1] = Car.Speed / 400;
        Brain.Forward();
        Car.Step(Brain.Output[0], Brain.Output[1]);
    }
}
