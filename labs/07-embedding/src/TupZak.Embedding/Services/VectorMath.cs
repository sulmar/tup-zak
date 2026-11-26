namespace TupZak.Embedding.Services;

public static class VectorMath
{
    /// <summary>
    /// Podobieństwo cosinusowe: cos(a, b) = a·b / (|a|·|b|), w zakresie [-1, 1].
    /// Mierzy kierunek wektorów, a nie ich długość. Wynik nie jest prawdopodobieństwem.
    /// </summary>
    public static double Cosine(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        if (a.Length != b.Length)
            throw new ArgumentException($"Wektory mają różne wymiary: {a.Length} i {b.Length}.");

        double dot = 0, normA = 0, normB = 0;
        for (int i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }

        if (normA == 0 || normB == 0)
            return 0;

        return dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
    }
}
