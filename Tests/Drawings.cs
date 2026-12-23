namespace Hairpin;

/// <summary>Made-up drawings, for training and checking on tracks nobody chose.</summary>
public static class Drawings
{
    /// <summary>A wobbly loop round the middle: anything from an egg to a string of hairpins.</summary>
    public static double[] Loop(Random random)
    {
        int waves = random.Next(1, 6);
        var size = Enumerable.Range(0, waves).Select(k => random.NextDouble() * 0.55 / Math.Sqrt(k + 1)).ToArray();
        var shift = Enumerable.Range(0, waves).Select(_ => random.NextDouble() * 2 * Math.PI).ToArray();
        double width = 250 + 230 * random.NextDouble(), height = 140 + 110 * random.NextDouble();
        int way = random.Next(2) * 2 - 1;
        return Enumerable.Range(0, 160).SelectMany(i =>
        {
            double t = way * 2 * Math.PI * i / 160, r = 0.8;
            for (int k = 0; k < waves; k++) r += size[k] * Math.Sin((k + 1) * t + shift[k]);
            r = Math.Clamp(r, 0.2, 1.15);
            return new[] { 500 + width * r * Math.Cos(t), 280 + height * r * Math.Sin(t) };
        }).ToArray();
    }

    /// <summary>A figure eight, leaning and lopsided: a road that crosses itself.</summary>
    public static double[] Eight(Random random)
    {
        double width = 300 + 130 * random.NextDouble(), height = 120 + 90 * random.NextDouble(), lean = 0.6 * random.NextDouble();
        return Enumerable.Range(0, 160).SelectMany(i =>
        {
            double t = 2 * Math.PI * i / 160;
            return new[] { 500 + width * Math.Sin(t), 280 + height * Math.Sin(2 * t + lean) };
        }).ToArray();
    }

    /// <summary>Four loops to one eight, all drawn with an unsteady hand.</summary>
    public static IEnumerable<Track> Tracks(Random random)
    {
        while (true)
        {
            var drawing = random.Next(5) == 0 ? Eight(random) : Loop(random);
            for (int i = 0; i < drawing.Length; i++) drawing[i] += 10 * random.NextDouble() - 5;
            if (Track.FromDrawing(drawing) is { } track) yield return track;
        }
    }
}
