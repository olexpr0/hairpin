using static System.Math;

namespace Hairpin;

/// <summary>
/// Learning without a teacher. Every generation drives until it crashes, stalls
/// or finishes; the ones that got furthest (then fastest) become the parents of
/// the next, with crossover and random mutation. No gradients, no recorded
/// laps, nobody telling it what a good line looks like.
/// </summary>
public sealed class Evolution
{
    public const int Population = 48, Laps = 2;
    const int Elites = 4, Parents = 12, Newcomers = 3;
    const int StallWindow = 2 * Car.Hz, StallSamples = 20, AfterFinish = Car.Hz;

    readonly Track track;
    readonly Random random;
    readonly double[] fitness = new double[Population];
    readonly bool[] running = new bool[Population];
    readonly int[] checkpoint = new int[Population];
    int finishedAt;

    public Driver[] Drivers { get; private set; }
    public int Generation { get; private set; } = 1;
    public int Steps { get; private set; }

    /// <summary>The fastest genome that has finished the whole race, and its time in steps.</summary>
    public double[]? Champion { get; private set; }
    public int ChampionSteps { get; private set; }

    /// <summary>Furthest anyone has got, 0..1 of the race.</summary>
    public double Furthest { get; private set; }

    /// <param name="start">A trained genome to begin from; without one, everybody starts out knowing nothing.</param>
    public Evolution(Track track, Random random, double[]? start = null)
    {
        this.track = track;
        this.random = random;
        Drivers = Enumerable.Range(0, Population)
            .Select(i => new Driver(track, start is null ? RandomGenes() : i == 0 ? start : Child(start, start, 0.2))).ToArray();
        if (start is not null && Solo(track, start).steps is > 0 and var steps) (Champion, ChampionSteps) = (start, steps);
        Begin();
    }

    /// <summary>One genome alone on the road: its finish time in steps (0 if it never gets there) and how far it got, 0..1.</summary>
    public static (int steps, double progress) Solo(Track track, double[] genes)
    {
        var driver = new Driver(track, genes);
        int goal = Laps * track.Count, checkpoint = 0;
        for (int step = 1; ; step++)
        {
            driver.Step();
            int progress = driver.Car.Progress;
            if (progress >= goal) return (step, 1);
            bool stalled = step % StallWindow == 0 && progress - checkpoint < StallSamples;
            if (step % StallWindow == 0) checkpoint = progress;
            if (!driver.Car.OnRoad || stalled) return (0, Max(0, (double)progress / goal));
        }
    }

    public int Goal => Laps * track.Count;
    public bool Running(int i) => running[i];
    public int Alive => running.Count(r => r);

    /// <summary>Whoever is in front, preferring cars still on the road.</summary>
    public int Leader
    {
        get
        {
            int best = 0;
            for (int i = 1; i < Population; i++)
                if ((running[i], Drivers[i].Car.Progress).CompareTo((running[best], Drivers[best].Car.Progress)) > 0) best = i;
            return best;
        }
    }

    public void Step()
    {
        Steps++;
        bool any = false;
        for (int i = 0; i < Population; i++)
        {
            if (!running[i]) continue;
            var car = Drivers[i].Car;
            Drivers[i].Step();
            fitness[i] = car.Progress;
            if (car.Progress >= Goal)
            {
                // Finishing beats any distance; among finishers, sooner is better.
                fitness[i] += 1e6 / Steps;
                running[i] = false;
                if (finishedAt == 0) finishedAt = Steps;
                if (Champion is null || Steps < ChampionSteps)
                    (Champion, ChampionSteps) = (Drivers[i].Brain.Genes, Steps);
            }
            else if (!car.OnRoad) running[i] = false;
            else if (Steps % StallWindow == 0)
            {
                running[i] = car.Progress - checkpoint[i] >= StallSamples;
                checkpoint[i] = car.Progress;
            }
            any |= running[i];
            Furthest = Max(Furthest, Min(1, (double)car.Progress / Goal));
        }
        if (!any || (finishedAt > 0 && Steps >= finishedAt + AfterFinish)) Breed();
    }

    void Breed()
    {
        var ranked = Enumerable.Range(0, Population).OrderByDescending(i => fitness[i])
            .Select(i => Drivers[i].Brain.Genes).ToArray();
        var next = new List<double[]>(ranked.Take(Elites));
        if (Champion is not null && !next.Contains(Champion)) next[^1] = Champion;
        for (int i = 0; i < Newcomers; i++) next.Add(RandomGenes());
        // Big jumps while nobody can finish, small ones to polish a line that works.
        double jump = Champion is null ? 0.5 : 0.2;
        while (next.Count < Population) next.Add(Child(Pick(ranked), Pick(ranked), jump));
        Drivers = next.Select(genes => new Driver(track, genes)).ToArray();
        Generation++;
        Begin();
    }

    void Begin()
    {
        Array.Clear(fitness);
        Array.Clear(checkpoint);
        Array.Fill(running, true);
        Steps = finishedAt = 0;
    }

    /// <summary>The smaller of two draws, so better ranks have more children.</summary>
    double[] Pick(double[][] ranked) => ranked[Min(random.Next(Parents), random.Next(Parents))];

    double[] Child(double[] a, double[] b, double jump)
    {
        var child = new double[a.Length];
        bool mix = random.NextDouble() < 0.5;
        for (int g = 0; g < child.Length; g++)
        {
            child[g] = mix && random.NextDouble() < 0.5 ? b[g] : a[g];
            if (random.NextDouble() < 0.12) child[g] += Gaussian() * jump;
        }
        return child;
    }

    double[] RandomGenes() => Enumerable.Range(0, Driver.Genes).Select(_ => Gaussian()).ToArray();

    double Gaussian() => Sqrt(-2 * Log(1 - random.NextDouble())) * Cos(2 * PI * random.NextDouble());
}
