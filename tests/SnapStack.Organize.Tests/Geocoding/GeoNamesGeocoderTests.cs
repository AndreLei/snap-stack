using SnapStack.Organize.Geocoding;

namespace SnapStack.Organize.Tests.Geocoding;

public class GeoNamesGeocoderTests : IDisposable
{
    private readonly string _tempDir;

    public GeoNamesGeocoderTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"snapstack_geo_test_{Guid.NewGuid()}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task Lookup_FindsNearestCity()
    {
        // Barcelona: 41.38879, 2.15899, ES
        var filePath = CreateGeoNamesFile(
            "3128760\tBarcelona\tBarcelona\t\t41.38879\t2.15899\tP\tPPLA\tES\t\t\t\t\t\t1620343\t12\t\t\t",
            "2988507\tParis\tParis\t\t48.85341\t2.3488\tP\tPPLA\tFR\t\t\t\t\t\t2138551\t42\t\t\t"
        );

        var geocoder = await GeoNamesGeocoder.LoadAsync(filePath);

        // Point near Barcelona
        var result = geocoder.Lookup(41.39, 2.16);

        Assert.NotNull(result);
        Assert.Equal("Barcelona", result.Value.City);
        Assert.Equal("ES", result.Value.CountryCode);
    }

    [Fact]
    public async Task Lookup_EmptyFile_ReturnsNull()
    {
        var filePath = CreateGeoNamesFile();

        var geocoder = await GeoNamesGeocoder.LoadAsync(filePath);
        var result = geocoder.Lookup(41.39, 2.16);

        Assert.Null(result);
    }

    [Fact]
    public async Task Lookup_SkipsMalformedLines()
    {
        var filePath = CreateGeoNamesFile(
            "bad line with too few fields",
            "3128760\tBarcelona\tBarcelona\t\t41.38879\t2.15899\tP\tPPLA\tES\t\t\t\t\t\t1620343\t12\t\t\t"
        );

        var geocoder = await GeoNamesGeocoder.LoadAsync(filePath);
        var result = geocoder.Lookup(41.39, 2.16);

        Assert.NotNull(result);
        Assert.Equal("Barcelona", result.Value.City);
    }

    private string CreateGeoNamesFile(params string[] lines)
    {
        var filePath = Path.Combine(_tempDir, "cities.txt");
        File.WriteAllLines(filePath, lines);
        return filePath;
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
