using Hairpin;

static void Check(bool ok, string what)
{
    if (!ok) throw new Exception("FAILED: " + what);
}

static double[] Shape(Func<double, (double x, double y)> at, int n = 160) =>
    Enumerable.Range(0, n).SelectMany(i => { var (x, y) = at(2 * Math.PI * i / n); return new[] { x, y }; }).ToArray();

// Network: a hand-computed 1-1-1 case, bias before weight in every neuron.
var tiny = new Network(1, 1, 1, [0.5, 2, -1, 3]);
tiny.Input[0] = 0.25;
tiny.Forward();
Check(Math.Abs(tiny.Output[0] - Math.Tanh(-1 + 3 * Math.Tanh(0.5 + 2 * 0.25))) < 1e-12, "forward pass");

var tracks = new Dictionary<string, double[]>
{
    ["oval"] = Shape(t => (500 + 380 * Math.Cos(t), 280 + 180 * Math.Sin(t))),
    ["figure eight"] = Shape(t => (500 + 400 * Math.Sin(t), 280 + 190 * Math.Sin(2 * t))),
    ["wobbly"] = Shape(t => (500 + (300 + 90 * Math.Sin(3 * t)) * Math.Cos(t), 280 + (160 + 50 * Math.Sin(3 * t)) * Math.Sin(t))),
    // The one the demo opens with.
    ["hairpin"] = [120, 300, 130, 130, 300, 80, 470, 110, 500, 230, 560, 300, 640, 230, 670, 100, 830, 80, 910, 190, 880, 330, 760, 390, 860, 480, 700, 500, 480, 470, 400, 370, 300, 330, 260, 440, 160, 460],
};

// Drawings that are not roads.
Check(Track.FromDrawing([]) is null, "empty");
Check(Track.FromDrawing([1, 2, 3, 4, double.NaN, 6]) is null, "NaN");
Check(Track.FromDrawing(Shape(t => (500 + 30 * Math.Cos(t), 280 + 30 * Math.Sin(t)))) is null, "a dot");
var noise = new Random(1);
var scribble = Track.FromDrawing(Enumerable.Range(0, 60).Select(i => noise.NextDouble() * (i % 2 == 0 ? 1000 : 560)).ToArray());
Check(scribble is null || scribble.X.All(double.IsFinite), "scribble");

foreach (var (name, points) in tracks)
{
    var track = Track.FromDrawing(points) ?? throw new Exception($"FAILED: {name} refused");
    for (int i = 0; i < track.Count; i++)
        Check(track.Room(track.X[i], track.Y[i]) > Track.HalfRoad - 5, $"{name}: centreline is on the road");

    var clock = System.Diagnostics.Stopwatch.StartNew();
    // Seeds are independent, so they run side by side.
    var runs = Enumerable.Range(0, 8).AsParallel().AsOrdered().Select(seed =>
    {
        var evolution = new Evolution(track, new Random(seed));
        while (evolution.Champion is null && evolution.Generation <= 60) evolution.Step();
        if (evolution.Champion is null) return (generation: -1, first: 0, polished: 0, furthest: evolution.Furthest);
        int generation = evolution.Generation, first = evolution.ChampionSteps;
        while (evolution.Generation < generation + 15) evolution.Step();

        // The race replays exactly what training saw, and an idle player never wins.
        var race = new Race(track, evolution.Champion);
        while (race.RivalSteps == 0 && race.Steps < 20_000) race.Step(0, 0);
        Check(race.RivalSteps == evolution.ChampionSteps, $"{name}: replay {race.RivalSteps} != {evolution.ChampionSteps}");
        Check(race.PlayerSteps == 0 && race.Player.Progress == 0, "idle player moved");
        return (generation, first, polished: evolution.ChampionSteps, furthest: 1.0);
    }).ToArray();
    Console.WriteLine($"{name,-13} {track.Count * Track.Spacing}u, finishes in generation {string.Join(' ', runs.Select(r => r.generation))}, "
        + $"race {runs.Average(r => r.first) / Car.Hz:0.0}s, 15 generations later {runs.Average(r => r.polished) / Car.Hz:0.0}s, {clock.ElapsedMilliseconds}ms");
    Check(runs.All(r => r.generation > 0), $"{name}: a seed never finished, furthest {runs.Min(r => r.furthest):0.00}");
}

// The trained network drives the opening track at sight, at a pace a person can beat, and nearly any other road.
// Where it cannot, a little practice has to be enough: somebody is waiting for the race.
Check(Trained.Genes.Length == Driver.Genes, "trained genome fits the network");
double opening = Evolution.Solo(Track.FromDrawing(tracks["hairpin"])!, Trained.Genes).steps / (double)Car.Hz;
Check(opening is > 17 and < 25, $"opening track in {opening:0.0}s");
var practice = Drawings.Tracks(new Random(99)).Take(400).ToArray().AsParallel().Select((track, i) =>
{
    var evolution = new Evolution(track, new Random(i), Trained.Genes);
    int steps = 0;
    for (; evolution.Champion is null && steps < 120 * Car.Hz; steps++) evolution.Step();
    return evolution.Champion is null ? double.PositiveInfinity : steps / (double)Car.Hz;
}).Order().ToArray();
int atSight = practice.Count(s => s == 0);
Console.WriteLine($"trained       opening track {opening:0.0}s, drives {atSight}/{practice.Length} unseen tracks at sight, "
    + $"practice on the rest: median {practice[atSight..].ElementAtOrDefault((practice.Length - atSight) / 2):0}s, worst {practice[^1]:0}s of driving");
Check(atSight >= 0.9 * practice.Length, "trained network needs practice too often");
Check(practice.Count(double.IsFinite) >= 0.99 * practice.Length, "practice does not help");

// People get grass and a tow back, never a dead car.
var oval = Track.FromDrawing(tracks["oval"])!;
var flatOut = new Race(oval, new double[Driver.Genes]);
for (int i = 0; i < 1200; i++)
{
    flatOut.Step(0, 1);
    Check(flatOut.Player.Offset < 4 * Track.HalfRoad, "player lost off the map");
}
Console.WriteLine("All checks passed.");
