namespace SnapStack.Deduplicate.Quality;

/// <summary>
/// Scores how much fine detail a photo holds in its most detailed regions. Higher is sharper. The score depends
/// on the subject as well as on focus (a sharp photo of smooth skin scores far below a sharp landscape), so it
/// is reliable for two things only: spotting photos with almost no detail at all (black frames, heavy blur),
/// and ranking shots of the same scene against each other.
/// </summary>
public static class SharpnessMeter
{
    private const int TilesPerSide = 8;
    private const int Directions = 4;

    // Only the most detailed tiles count, so a portrait with a deliberately blurred background or a landscape
    // that is half sky is not mistaken for a blurry photo.
    private const int TilesScored = 6;

    /// <param name="luminance">Row-major 8-bit grayscale pixels.</param>
    public static double Measure(ReadOnlySpan<byte> luminance, int width, int height)
    {
        var tileWidth = width / TilesPerSide;
        var tileHeight = height / TilesPerSide;
        if (tileWidth < 3 || tileHeight < 3)
            return DirectionalEnergy(luminance, width, 0, 0, width, height).Min();

        var tiles = new List<double[]>(TilesPerSide * TilesPerSide);
        for (var ty = 0; ty < TilesPerSide; ty++)
            for (var tx = 0; tx < TilesPerSide; tx++)
                tiles.Add(DirectionalEnergy(luminance, width, tx * tileWidth, ty * tileHeight, tileWidth, tileHeight));

        var mostDetailed = tiles.OrderByDescending(tile => tile.Sum()).Take(TilesScored).ToList();

        // Camera shake smears detail along one direction and leaves the others crisp, so the score is the energy
        // in the weakest direction. That direction is chosen for the image as a whole: inside a single tile a
        // perfectly sharp straight edge has no detail along itself, and real photos are mostly such edges.
        return Enumerable.Range(0, Directions).Min(d => mostDetailed.Average(tile => tile[d]));
    }

    /// <summary>Mean squared second derivative along horizontal, vertical and both diagonals.</summary>
    private static double[] DirectionalEnergy(ReadOnlySpan<byte> luminance, int stride, int left, int top, int width, int height)
    {
        ReadOnlySpan<int> offsets = [1, stride, stride + 1, stride - 1];
        var energy = new double[Directions];
        var count = 0;

        for (var y = top + 1; y < top + height - 1; y++)
        {
            for (var x = left + 1; x < left + width - 1; x++)
            {
                var i = y * stride + x;
                for (var d = 0; d < Directions; d++)
                {
                    var secondDerivative = luminance[i - offsets[d]] + luminance[i + offsets[d]] - 2 * luminance[i];
                    energy[d] += secondDerivative * secondDerivative;
                }

                count++;
            }
        }

        if (count == 0) return energy;

        // Diagonal neighbours are √2 further apart, which inflates a second difference by ~2x (energy by ~4x).
        energy[2] /= 4;
        energy[3] /= 4;
        for (var d = 0; d < Directions; d++)
            energy[d] /= count;

        return energy;
    }
}
