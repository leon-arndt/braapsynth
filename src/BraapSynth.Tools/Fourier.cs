namespace BraapSynth.Tools;

/// <summary>The fast Fourier transform: splits a sound into its frequencies.</summary>
public static class Fourier
{
    /// <summary>Works on the two lists in place. Their length must be a power of two, such as 4096.</summary>
    public static void Transform(double[] real, double[] imaginary)
    {
        int n = real.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i >= j) continue;
            (real[i], real[j]) = (real[j], real[i]);
            (imaginary[i], imaginary[j]) = (imaginary[j], imaginary[i]);
        }
        for (int length = 2; length <= n; length <<= 1)
        {
            double angle = -2 * Math.PI / length;
            for (int k = 0; k < length / 2; k++)
            {
                double cos = Math.Cos(angle * k), sin = Math.Sin(angle * k);
                for (int i = k; i < n; i += length)
                {
                    int other = i + length / 2;
                    double r = real[other] * cos - imaginary[other] * sin;
                    double m = real[other] * sin + imaginary[other] * cos;
                    real[other] = real[i] - r;
                    imaginary[other] = imaginary[i] - m;
                    real[i] += r;
                    imaginary[i] += m;
                }
            }
        }
    }
}
