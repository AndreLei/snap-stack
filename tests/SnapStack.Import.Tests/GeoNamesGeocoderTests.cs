using SnapStack.Organize.Geocoding;

namespace SnapStack.Import.Tests;

public class GeoNamesGeocoderTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dataFile;

    public GeoNamesGeocoderTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"snapstack_test_{Guid.NewGuid()}");
        Directory.CreateDirectory(_tempDir);

        // GeoNames cities15000.txt format: tab-separated
        // Fields: geonameid, name, asciiname, alternatenames, latitude, longitude,
        //         feature_class, feature_code, country_code, cc2, admin1, admin2,
        //         admin3, admin4, population, elevation, dem, timezone, modification_date
        _dataFile = Path.Combine(_tempDir, "cities15000.txt");
        File.WriteAllText(_dataFile, string.Join("\n",
        [
            "3128760\tBarcelona\tBarcelona\t\t41.38879\t2.15899\tP\tPPLA\tES\t\t56\t08\t08019\t\t1620343\t\t47\tEurope/Madrid\t2024-01-01",
            "2950159\tBerlin\tBerlin\t\t52.52437\t13.41053\tP\tPPLA\tDE\t\t16\t00\t\t\t3748148\t\t34\tEurope/Berlin\t2024-01-01",
            "5128581\tNew York City\tNew York City\t\t40.71427\t-74.00597\tP\tPPLA\tUS\t\t36\t061\t\t\t8175133\t\t10\tAmerica/New_York\t2024-01-01"
        ]));
    }

    [Fact]
    public async Task Lookup_NearBarcelona_ReturnsBarcelonaSpain()
    {
        var geocoder = await GeoNamesGeocoder.LoadAsync(_dataFile);

        var result = geocoder.Lookup(41.39, 2.16);

        Assert.NotNull(result);
        Assert.Equal("Barcelona", result.Value.City);
        Assert.Equal("ES", result.Value.CountryCode);
    }

    [Fact]
    public async Task Lookup_NearBerlin_ReturnsBerlinGermany()
    {
        var geocoder = await GeoNamesGeocoder.LoadAsync(_dataFile);

        var result = geocoder.Lookup(52.52, 13.41);

        Assert.NotNull(result);
        Assert.Equal("Berlin", result.Value.City);
        Assert.Equal("DE", result.Value.CountryCode);
    }

    [Fact]
    public async Task Lookup_MiddleOfOcean_ReturnsNearestCity()
    {
        var geocoder = await GeoNamesGeocoder.LoadAsync(_dataFile);

        // Middle of the Atlantic — should still return the nearest city
        var result = geocoder.Lookup(40.0, -30.0);

        Assert.NotNull(result);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
