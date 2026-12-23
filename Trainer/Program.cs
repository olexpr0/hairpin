using System.Globalization;
using Hairpin;

// Trains the network people race against: evolution again, but on many tracks
// at once, so that it learns to drive and not to repeat one road by heart.
//   dotnet run --project Trainer -c Release            prints the genes for src/Trained.cs
const int Population = 256, Parents = 32, Roads = 24, Exam = 1000;
const double Target = 20; // seconds on the opening track: a rival that a person can beat
int seconds = args.Length > 0 ? int.Parse(args[0]) : 45;
var random = new Random(7);
double[] site = [120, 300, 130, 130, 300, 80, 470, 110, 500, 230, 560, 300, 640, 230, 670, 100, 830, 80, 910, 190, 880, 330, 760, 390, 860, 480, 700, 500, 480, 470, 400, 370, 300, 330, 260, 440, 160, 460];
var opening = Track.FromDrawing(site)!;
var unseen = Drawings.Tracks(new Random(12345)).Take(Exam).ToArray();

double Gaussian() => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());

// Distance first; time only counts for a finish, so a careful driver beats a fast one that crashes.
static double Score(Track track, double[] genes)
{
    var (steps, progress) = Evolution.Solo(track, genes);
    return steps == 0 ? progress : 1.5 + 0.5 * Math.Min(1, track.Count * Track.Spacing * Evolution.Laps / 400 * Car.Hz / steps);
}

var people = Enumerable.Range(0, Population).Select(_ => Enumerable.Range(0, Driver.Genes).Select(_ => Gaussian()).ToArray()).ToArray();
var best = (genes: people[0], grade: double.MinValue);
var clock = System.Diagnostics.Stopwatch.StartNew();
for (int generation = 1; clock.Elapsed.TotalSeconds < seconds; generation++)
{
    // Fresh roads every generation: nothing to memorise.
    Track[] roads = [opening, .. Drawings.Tracks(random).Take(Roads - 1)];
    var ranked = people.AsParallel().Select(genes => (genes, score: roads.Sum(road => Score(road, genes))))
        .OrderByDescending(p => p.score).ToArray();
    if (generation % 4 == 0)
        foreach (var (genes, _) in ranked.Take(3))
        {
            var exam = unseen.AsParallel().Select(road => Evolution.Solo(road, genes).steps).ToArray();
            double time = Evolution.Solo(opening, genes).steps / (double)Car.Hz;
            int finished = exam.Count(s => s > 0);
            // A second off the target weighs as much as failing one track in a hundred.
            double grade = finished * 100.0 / Exam - Math.Abs(time - Target);
            if (time == 0 || grade <= best.grade) continue;
            best = (genes, grade);
            Console.Error.WriteLine($"{clock.Elapsed.TotalSeconds,4:0}s generation {generation}: finishes {finished}/{Exam} unseen tracks, opening track in {time:0.0}s");
        }
    double jump = 0.35 * Math.Pow(0.15, clock.Elapsed.TotalSeconds / seconds);
    people = [.. ranked.Take(8).Select(p => p.genes), .. Enumerable.Range(0, Population - 8).Select(_ =>
    {
        double[] Pick() => ranked[Math.Min(random.Next(Parents), random.Next(Parents))].genes;
        var (a, b) = (Pick(), Pick());
        bool mix = random.NextDouble() < 0.5;
        return a.Select((gene, g) => (mix && random.NextDouble() < 0.5 ? b[g] : gene) + (random.NextDouble() < 0.12 ? Gaussian() * jump : 0)).ToArray();
    })];
}
Console.WriteLine(string.Join(", ", best.genes.Select(g => g.ToString("0.####", CultureInfo.InvariantCulture))));
