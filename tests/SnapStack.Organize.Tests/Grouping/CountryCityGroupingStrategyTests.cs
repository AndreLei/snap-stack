using SnapStack.Core.Models;
using SnapStack.Organize.Grouping;

namespace SnapStack.Organize.Tests.Grouping;

public class CountryCityGroupingStrategyTests
{
    private readonly CountryCityGroupingStrategy _strategy = new();

    [Fact]
    public void GetAlbumPath_WithAllMetadata_ReturnsCountryCityDate()
    {
        var photo = CreatePhoto(country: "ES", city: "Barcelona", dateTaken: new DateTime(2024, 3, 15));

        var path = _strategy.GetAlbumPath(photo);

        Assert.Equal(Path.Combine("ES", "Barcelona", "2024-03-15"), path);
    }

    [Fact]
    public void GetAlbumPath_NoLocation_ReturnsUnknownLocationWithDate()
    {
        var photo = CreatePhoto(country: null, city: null, dateTaken: new DateTime(2024, 3, 15));

        var path = _strategy.GetAlbumPath(photo);

        Assert.Equal(Path.Combine("Unknown Location", "2024-03-15"), path);
    }

    [Fact]
    public void GetAlbumPath_NoDate_ReturnsLocationWithUnknownDate()
    {
        var photo = CreatePhoto(country: "ES", city: "Barcelona", dateTaken: null);

        var path = _strategy.GetAlbumPath(photo);

        Assert.Equal(Path.Combine("ES", "Barcelona", "Unknown Date"), path);
    }

    [Fact]
    public void GetAlbumPath_NoMetadata_ReturnsUnsorted()
    {
        var photo = CreatePhoto(country: null, city: null, dateTaken: null);

        var path = _strategy.GetAlbumPath(photo);

        Assert.Equal("Unsorted", path);
    }

    [Fact]
    public void GetAlbumPath_HasCountryNoCity_UsesCountryWithUnknownCity()
    {
        var photo = CreatePhoto(country: "ES", city: null, dateTaken: new DateTime(2024, 3, 15));

        var path = _strategy.GetAlbumPath(photo);

        Assert.Equal(Path.Combine("ES", "Unknown City", "2024-03-15"), path);
    }

    [Fact]
    public void GetAlbumPath_HasCityNoCountry_UsesUnknownCountry()
    {
        var photo = CreatePhoto(country: null, city: "Barcelona", dateTaken: new DateTime(2024, 3, 15));

        Assert.Equal(Path.Combine("Unknown Country", "Barcelona", "2024-03-15"), _strategy.GetAlbumPath(photo));
    }

    [Fact]
    public void GetAlbumPath_CityWithInvalidFolderChars_IsSanitized()
    {
        var photo = CreatePhoto(country: "XX", city: "Name/With:Bad?Chars.", dateTaken: new DateTime(2024, 3, 15));

        var path = _strategy.GetAlbumPath(photo);

        var city = path.Split(Path.DirectorySeparatorChar)[1];
        Assert.DoesNotContain(city, c => Path.GetInvalidFileNameChars().Contains(c));
        Assert.False(city.EndsWith('.'));
    }

    private static PhotoRecord CreatePhoto(string? country, string? city, DateTime? dateTaken) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = "/test/photo.jpg",
        FileName = "photo.jpg",
        FileHash = Guid.NewGuid().ToString(),
        Country = country,
        City = city,
        DateTaken = dateTaken
    };
}
