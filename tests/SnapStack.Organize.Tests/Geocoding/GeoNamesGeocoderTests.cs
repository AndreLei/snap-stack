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
    public async Task Lookup_PointInsideCityDistrict_ReturnsTheCityNotTheDistrict()
    {
        var filePath = CreateGeoNamesFile(
            "3128760\tBarcelona\tBarcelona\t\t41.38879\t2.15899\tP\tPPLA\tES\t\t\t\t\t\t1620343\t12\t\t\t",
            "6690786\tDreta de l'Eixample\tDreta de l'Eixample\t\t41.39606\t2.16688\tP\tPPLX\tES\t\t\t\t\t\t43715\t48\t\t\t");

        var geocoder = await GeoNamesGeocoder.LoadAsync(filePath);

        Assert.Equal("Barcelona", geocoder.Lookup(41.396, 2.167)!.Value.City);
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

    [Fact]
    public async Task Lookup_AcrossAntimeridian_FindsNearestCity()
    {
        var filePath = CreateGeoNamesFile(
            "2198148	Suva	Suva		-18.14161	178.44149	P	PPLC	FJ						77366				",
            "4035413	Apia	Apia		-13.83333	-171.76666	P	PPLC	WS						40407				",
            "2193733	Auckland	Auckland		-36.84853	174.76349	P	PPLA	NZ						417910				"
        );

        var geocoder = await GeoNamesGeocoder.LoadAsync(filePath);

        // Just east of the 180th meridian: ~220 km from Suva, ~880 km from Apia. Without wrap-around Apia would win.
        var result = geocoder.Lookup(-17.5, -179.5);

        Assert.Equal("Suva", result!.Value.City);
    }

    [Fact]
    public async Task Lookup_PicksNearestAmongNeighbours()
    {
        var filePath = CreateGeoNamesFile(
            "3196359	Ljubljana	Ljubljana		46.05108	14.50513	P	PPLC	SI						284355				",
            "3195506	Maribor	Maribor		46.55472	15.64667	P	PPLA	SI						111730				",
            "3186886	Zagreb	Zagreb		45.81444	15.97798	P	PPLC	HR						698966				"
        );

        var geocoder = await GeoNamesGeocoder.LoadAsync(filePath);

        Assert.Equal("Maribor", geocoder.Lookup(46.5, 15.6)!.Value.City);
        Assert.Equal("Zagreb", geocoder.Lookup(45.8, 15.9)!.Value.City);
        Assert.Equal("Ljubljana", geocoder.Lookup(46.0, 14.5)!.Value.City);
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
