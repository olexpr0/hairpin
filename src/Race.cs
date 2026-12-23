namespace Hairpin;

/// <summary>
/// One person against one genome over the same distance, with the same physics.
/// The network starts from the exact spot it trained on and the simulation is
/// deterministic, so it always drives the race it is known to be able to finish.
/// The cars pass through each other.
/// </summary>
public sealed class Race(Track track, double[] genes)
{
    readonly int goal = Evolution.Laps * track.Count;

    public Car Player { get; } = new(track, Track.HalfRoad / 2);
    public Driver Rival { get; } = new(track, genes);
    public int Steps { get; private set; }

    /// <summary>Finish times in steps, 0 while still driving.</summary>
    public int PlayerSteps { get; private set; }
    public int RivalSteps { get; private set; }

    public void Step(double steer, double throttle)
    {
        Steps++;
        if (PlayerSteps == 0)
        {
            Player.Step(steer, throttle);
            Player.Forgive();
            if (Player.Progress >= goal) PlayerSteps = Steps;
        }
        if (RivalSteps == 0)
        {
            Rival.Step();
            if (Rival.Car.Progress >= goal) RivalSteps = Steps;
        }
    }
}
