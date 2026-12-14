using SnapStack.Deduplicate.Quality;

namespace SnapStack.Deduplicate.Tests.Quality;

public class SharpnessMeterTests
{
    private const int Size = 256;

    [Fact]
    public void Measure_FlatImage_ScoresZero()
    {
        var flat = Enumerable.Repeat((byte)128, Size * Size).ToArray();

        Assert.Equal(0, SharpnessMeter.Measure(flat, Size, Size));
    }

    [Fact]
    public void Measure_DetailedImage_ScoresFarAboveSmoothGradient()
    {
        var gradient = Pixels((x, _) => (byte)x);

        Assert.True(SharpnessMeter.Measure(Checkerboard(), Size, Size) > 100 * (SharpnessMeter.Measure(gradient, Size, Size) + 1));
    }

    [Fact]
    public void Measure_DetailSmearedInOneDirection_ScoresLow()
    {
        // Camera shake: stripes are crisp across the shake direction but carry no detail along it.
        var stripes = Pixels((x, _) => x / 4 % 2 == 0 ? (byte)230 : (byte)20);

        Assert.Equal(0, SharpnessMeter.Measure(stripes, Size, Size));
    }

    [Fact]
    public void Measure_SharpSubjectOnPlainBackground_ScoresLikeAFullySharpImage()
    {
        var checkerboard = Checkerboard();
        var subjectOnly = Pixels((x, y) => x < Size / 2 && y < Size / 2 ? checkerboard[y * Size + x] : (byte)128);

        Assert.Equal(SharpnessMeter.Measure(checkerboard, Size, Size), SharpnessMeter.Measure(subjectOnly, Size, Size), precision: 3);
    }

    [Fact]
    public void Measure_ImageTooSmallForTiles_StillScores()
    {
        byte[] tiny = [10, 200, 30, 90, 250, 0, 120, 60, 40, 180, 255, 20, 70, 5, 140, 220];

        Assert.True(SharpnessMeter.Measure(tiny, 4, 4) > 0);
    }

    private static byte[] Checkerboard() => Pixels((x, y) => (x / 4 + y / 4) % 2 == 0 ? (byte)230 : (byte)20);

    private static byte[] Pixels(Func<int, int, byte> value)
    {
        var pixels = new byte[Size * Size];
        for (var y = 0; y < Size; y++)
            for (var x = 0; x < Size; x++)
                pixels[y * Size + x] = value(x, y);
        return pixels;
    }
}
