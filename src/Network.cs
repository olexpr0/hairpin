using static System.Math;

namespace Hairpin;

/// <summary>
/// A feed-forward network with one hidden layer and tanh everywhere. All the
/// weights and biases live in one flat array, so evolution can treat a whole
/// brain as a genome without knowing anything about layers.
/// </summary>
public sealed class Network(int inputs, int hidden, int outputs, double[] genes)
{
    public static int GeneCount(int inputs, int hidden, int outputs) =>
        (inputs + 1) * hidden + (hidden + 1) * outputs;

    public double[] Genes { get; } = genes.Length == GeneCount(inputs, hidden, outputs)
        ? genes
        : throw new ArgumentException("Wrong number of genes", nameof(genes));

    public double[] Input { get; } = new double[inputs];
    public double[] Hidden { get; } = new double[hidden];
    public double[] Output { get; } = new double[outputs];

    /// <summary>Reads <see cref="Input"/>, fills <see cref="Hidden"/> and <see cref="Output"/>.</summary>
    public void Forward()
    {
        int next = Layer(Input, Hidden, 0);
        Layer(Hidden, Output, next);
    }

    // Each neuron's genes sit together: its bias, then one weight per input.
    int Layer(double[] from, double[] to, int gene)
    {
        for (int n = 0; n < to.Length; n++)
        {
            double sum = Genes[gene++];
            for (int i = 0; i < from.Length; i++) sum += Genes[gene++] * from[i];
            to[n] = Tanh(sum);
        }
        return gene;
    }
}
