using System.Runtime.InteropServices.JavaScript;

namespace Hairpin;

/// <summary>
/// The whole surface the page sees. Everything crosses as flat number arrays;
/// worker.js is the only reader and names the fields.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform("browser")]
public static partial class Engine
{
    static Track? track;
    static Evolution? evolution;
    static Race? race;

    public static void Main() { }

    /// <summary>
    /// Builds a road and a population, either descended from the trained network
    /// or knowing nothing. Returns the centreline, or nothing if the drawing is unusable.
    /// </summary>
    [JSExport]
    public static double[] Load(double[] points, bool trained)
    {
        if (Track.FromDrawing(points) is not { } made) return [];
        track = made;
        evolution = new Evolution(made, Random.Shared, trained ? Trained.Genes : null);
        race = null;
        return [.. made.X.SelectMany((x, i) => new[] { x, made.Y[i] })];
    }

    [JSExport]
    public static double[] Train(int steps)
    {
        var e = evolution ?? throw new InvalidOperationException("Load a track first");
        for (int i = 0; i < steps; i++) e.Step();
        int leader = e.Leader;
        var brain = e.Drivers[leader].Brain;
        return
        [
            e.Generation, e.Alive, e.Furthest, (double)e.ChampionSteps / Car.Hz, leader,
            .. brain.Input, .. brain.Hidden, .. brain.Output,
            .. e.Drivers.SelectMany((d, i) => new[] { d.Car.X, d.Car.Y, d.Car.Heading, e.Running(i) ? 1 : 0 }),
        ];
    }

    /// <summary>The weights behind the last snapshot's leader, for drawing its brain.</summary>
    [JSExport]
    public static double[] Genes() => evolution is { } e ? e.Drivers[e.Leader].Brain.Genes : [];

    /// <summary>The rival's time in seconds, then its weights. Nothing until something has learned to finish.</summary>
    [JSExport]
    public static double[] StartRace()
    {
        if (track is null || evolution?.Champion is not { } champion) return [];
        race = new Race(track, champion);
        return [(double)evolution.ChampionSteps / Car.Hz, .. champion];
    }

    [JSExport]
    public static double[] Drive(int steps, double steer, double throttle)
    {
        var r = race ?? throw new InvalidOperationException("No race started");
        for (int i = 0; i < steps; i++) r.Step(steer, throttle);
        double goal = Evolution.Laps * track!.Count;
        var (me, rival) = (r.Player, r.Rival.Car);
        return
        [
            (double)r.Steps / Car.Hz, (double)r.PlayerSteps / Car.Hz, (double)r.RivalSteps / Car.Hz,
            me.X, me.Y, me.Heading, me.Speed, Math.Clamp(me.Progress / goal, 0, 1), me.OnRoad ? 1 : 0,
            rival.X, rival.Y, rival.Heading, rival.Speed, Math.Clamp(rival.Progress / goal, 0, 1),
            .. r.Rival.Brain.Input, .. r.Rival.Brain.Hidden, .. r.Rival.Brain.Output,
        ];
    }
}
