using SnapStack.Core.Models;
using SnapStack.Organize.Grouping;

namespace SnapStack.Organize.Tests.Grouping;

public class DateGroupingStrategyTests
{
    private static readonly DateTime Day = new(2024, 3, 15, 10, 0, 0);
    private readonly DateGroupingStrategy _strategy = new();

    [Fact]
    public void GetAlbumPaths_DatedPhotoWithCity_YearThenDayAndCity()
    {
        var paths = _strategy.GetAlbumPaths([CreatePhoto(Day, "Barcelona")]);

        Assert.Equal([Path.Combine("2024", "2024-03-15 Barcelona")], paths);
    }

    [Fact]
    public void GetAlbumPaths_PhotoWithoutGps_JoinsTheSameDayFolderAsLocatedPhotos()
    {
        var paths = _strategy.GetAlbumPaths([CreatePhoto(Day, "Barcelona"), CreatePhoto(Day.AddHours(3), city: null)]);

        Assert.Equal(paths[0], paths[1]);
    }

    [Fact]
    public void GetAlbumPaths_DayAcrossSeveralCities_OneFolderNamedAfterTheMostCommon()
    {
        var paths = _strategy.GetAlbumPaths(
        [
            CreatePhoto(Day, "Girona"),
            CreatePhoto(Day.AddHours(2), "Barcelona"),
            CreatePhoto(Day.AddHours(3), "Barcelona")
        ]);

        Assert.All(paths, p => Assert.Equal(Path.Combine("2024", "2024-03-15 Barcelona"), p));
    }

    [Fact]
    public void GetAlbumPaths_DayWithoutAnyLocation_DateOnly()
    {
        var paths = _strategy.GetAlbumPaths([CreatePhoto(Day, city: null)]);

        Assert.Equal([Path.Combine("2024", "2024-03-15")], paths);
    }

    [Fact]
    public void GetAlbumPaths_UndatedPhoto_GoesToUndated()
    {
        var paths = _strategy.GetAlbumPaths([CreatePhoto(dateTaken: null, "Barcelona")]);

        Assert.Equal(["Undated"], paths);
    }

    [Fact]
    public void GetAlbumPaths_CityWithInvalidCharacters_IsSanitized()
    {
        var paths = _strategy.GetAlbumPaths([CreatePhoto(Day, "Sant Pere/Santa Caterina.")]);

        Assert.Equal([Path.Combine("2024", "2024-03-15 Sant Pere_Santa Caterina")], paths);
    }

    [Fact]
    public void GetAlbumPaths_KeepsInputOrder()
    {
        var paths = _strategy.GetAlbumPaths(
        [
            CreatePhoto(Day.AddDays(1), "Girona"),
            CreatePhoto(dateTaken: null, city: null),
            CreatePhoto(Day, "Barcelona")
        ]);

        Assert.Equal(
            [Path.Combine("2024", "2024-03-16 Girona"), "Undated", Path.Combine("2024", "2024-03-15 Barcelona")],
            paths);
    }

    private static PhotoRecord CreatePhoto(DateTime? dateTaken, string? city) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = $"/test/{Guid.NewGuid()}.jpg",
        FileName = "photo.jpg",
        FileHash = Guid.NewGuid().ToString(),
        DateTaken = dateTaken,
        City = city,
        Country = city is null ? null : "ES"
    };
}
