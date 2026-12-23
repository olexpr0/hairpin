using static System.Math;

namespace Hairpin;

/// <summary>
/// A closed road built from whatever somebody scribbled. The centreline is
/// evenly spaced samples; distances to the kerb come from a precomputed grid,
/// which makes a sensor ray a handful of lookups instead of hundreds of
/// segment intersections.
/// </summary>
public sealed class Track
{
    public const double Width = 1000, Height = 560, HalfRoad = 32, Spacing = 8;
    const double Margin = HalfRoad + 10, MinLength = 900, MaxLength = 7000, MinRadius = 30;
    const int Cell = 4, Columns = (int)Width / Cell, Rows = (int)Height / Cell;

    public double[] X { get; }
    public double[] Y { get; }
    public int Count => X.Length;

    /// <summary>Per cell: distance to the nearest kerb, 0 when off the road.</summary>
    readonly double[] room = new double[Columns * Rows];

    Track(double[] x, double[] y)
    {
        X = x;
        Y = y;
        for (int i = 0; i < Count; i++) Pave(X[i], Y[i]);
    }

    /// <summary>Flat x,y pairs in; null when they cannot be made into a road.</summary>
    public static Track? FromDrawing(double[] points)
    {
        if (points.Length < 6 || points.Length % 2 != 0 || !points.All(double.IsFinite)) return null;
        int n = points.Length / 2;
        var x = new double[n];
        var y = new double[n];
        for (int i = 0; i < n; i++)
        {
            x[i] = Clamp(points[2 * i], Margin, Width - Margin);
            y[i] = Clamp(points[2 * i + 1], Margin, Height - Margin);
        }
        double length = Length(x, y);
        if (length < MinLength || length > MaxLength) return null;
        (x, y) = Resample(x, y);

        // Smooth until every corner is one a car can physically take. A shaky
        // line needs a few rounds; a scribble shrinks to nothing and is refused.
        for (int round = 0; ; round++)
        {
            for (int pass = 0; pass < 4; pass++) (x, y) = (Smooth(x), Smooth(y));
            (x, y) = Resample(x, y);
            if (Length(x, y) < MinLength) return null;
            if (round >= 2 && TightestRadius(x, y) >= MinRadius) break;
            if (round == 60) return null;
        }

        int start = Straightest(x, y);
        return new Track(Rotate(x, start), Rotate(y, start));
    }

    public double Heading(int i)
    {
        int next = (i + 1) % Count;
        return Atan2(Y[next] - Y[i], X[next] - X[i]);
    }

    /// <summary>Distance from a point to the nearest kerb; 0 off the road.</summary>
    public double Room(double x, double y)
    {
        int column = (int)(x / Cell), row = (int)(y / Cell);
        return x < 0 || y < 0 || column >= Columns || row >= Rows ? 0 : room[row * Columns + column];
    }

    /// <summary>How far the road goes on in a direction, 0..1 of <paramref name="range"/>.</summary>
    public double Look(double x, double y, double angle, double range)
    {
        double dx = Cos(angle), dy = Sin(angle), t = 0;
        while (t < range)
        {
            double clear = Room(x + dx * t, y + dy * t);
            if (clear <= 0) break;
            t += Max(clear, 3);
        }
        return Min(t, range) / range;
    }

    /// <summary>
    /// Moves <paramref name="index"/> to the closest nearby sample and returns
    /// how many samples that was. Only looks close by, so where the road crosses
    /// itself a car stays on its own piece and nobody can take a short cut.
    /// </summary>
    public int Follow(double x, double y, ref int index, out double distance)
    {
        int best = 0;
        double nearest = double.MaxValue;
        for (int step = -4; step <= 6; step++)
        {
            int i = (index + step + Count) % Count;
            double dx = x - X[i], dy = y - Y[i], d = dx * dx + dy * dy;
            if (d < nearest) (nearest, best) = (d, step);
        }
        index = (index + best + Count) % Count;
        distance = Sqrt(nearest);
        return best;
    }

    void Pave(double cx, double cy)
    {
        int reach = (int)Ceiling(HalfRoad / Cell);
        int column = (int)(cx / Cell), row = (int)(cy / Cell);
        for (int r = Max(0, row - reach); r <= Min(Rows - 1, row + reach); r++)
            for (int c = Max(0, column - reach); c <= Min(Columns - 1, column + reach); c++)
            {
                double dx = (c + 0.5) * Cell - cx, dy = (r + 0.5) * Cell - cy;
                double clear = HalfRoad - Sqrt(dx * dx + dy * dy);
                if (clear > room[r * Columns + c]) room[r * Columns + c] = clear;
            }
    }

    static double Length(double[] x, double[] y)
    {
        double sum = 0;
        for (int i = 0, j = x.Length - 1; i < x.Length; j = i++) sum += Hypot(x[i] - x[j], y[i] - y[j]);
        return sum;
    }

    /// <summary>Walks the closed line and drops a sample every ~Spacing units.</summary>
    static (double[], double[]) Resample(double[] x, double[] y)
    {
        double length = Length(x, y);
        int count = (int)Round(length / Spacing);
        double gap = length / count, walked = 0;
        var rx = new double[count];
        var ry = new double[count];
        int made = 0;
        for (int i = 0; i < x.Length && made < count; i++)
        {
            int j = (i + 1) % x.Length;
            double segment = Hypot(x[j] - x[i], y[j] - y[i]);
            while (made < count && made * gap <= walked + segment)
            {
                double t = segment == 0 ? 0 : (made * gap - walked) / segment;
                rx[made] = x[i] + t * (x[j] - x[i]);
                ry[made++] = y[i] + t * (y[j] - y[i]);
            }
            walked += segment;
        }
        // Rounding can leave the very last sample unplaced; it belongs at the seam.
        for (; made < count; made++) (rx[made], ry[made]) = (x[^1], y[^1]);
        return (rx, ry);
    }

    static double[] Smooth(double[] v)
    {
        var smooth = new double[v.Length];
        for (int i = 0; i < v.Length; i++)
            smooth[i] = (v[(i + v.Length - 1) % v.Length] + 2 * v[i] + v[(i + 1) % v.Length]) / 4;
        return smooth;
    }

    static double Bend(double[] x, double[] y, int i)
    {
        int n = x.Length, before = (i + n - 1) % n, after = (i + 1) % n;
        double a = Atan2(y[i] - y[before], x[i] - x[before]), b = Atan2(y[after] - y[i], x[after] - x[i]);
        return Abs(IEEERemainder(b - a, 2 * PI));
    }

    static double TightestRadius(double[] x, double[] y) =>
        Spacing / Max(1e-9, Enumerable.Range(0, x.Length).Max(i => Bend(x, y, i)));

    /// <summary>The start line goes where there is the most room to get going.</summary>
    static int Straightest(double[] x, double[] y)
    {
        double Bends(int i) => Enumerable.Range(0, 24).Sum(k => Bend(x, y, (i + k - 6 + x.Length) % x.Length));
        return Enumerable.Range(0, x.Length).MinBy(Bends);
    }

    static double[] Rotate(double[] v, int by) => [.. v[by..], .. v[..by]];
    static double Hypot(double a, double b) => Sqrt(a * a + b * b);
}
