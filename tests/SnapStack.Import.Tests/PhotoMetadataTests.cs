using SnapStack.Import.Metadata;

namespace SnapStack.Import.Tests;

public class PhotoMetadataTests
{
    [Fact]
    public void MergeWith_FillsMissingFieldsFromFallback()
    {
        var json = new PhotoMetadata { DateTakenUtc = new DateTime(2024, 3, 15, 12, 0, 0, DateTimeKind.Utc) };
        var exif = new PhotoMetadata
        {
            DateTaken = new DateTime(2024, 3, 15, 14, 0, 0),
            Latitude = 41.38,
            Longitude = 2.17,
            Width = 4000,
            Height = 3000
        };

        var merged = json.MergeWith(exif);

        Assert.Equal(json.DateTakenUtc, merged.DateTakenUtc);
        Assert.Equal(exif.DateTaken, merged.DateTaken);
        Assert.Equal(41.38, merged.Latitude);
        Assert.Equal(2.17, merged.Longitude);
        Assert.Equal(4000, merged.Width);
    }

    [Fact]
    public void MergeWith_PrimaryValuesWin()
    {
        var primary = new PhotoMetadata { Latitude = 1, Longitude = 2, Description = "primary" };
        var fallback = new PhotoMetadata { Latitude = 3, Longitude = 4, Description = "fallback" };

        var merged = primary.MergeWith(fallback);

        Assert.Equal(1, merged.Latitude);
        Assert.Equal(2, merged.Longitude);
        Assert.Equal("primary", merged.Description);
    }

    [Fact]
    public void MergeWith_IncompleteCoordinates_TakesBothFromFallback()
    {
        var primary = new PhotoMetadata { Latitude = 1 };
        var fallback = new PhotoMetadata { Latitude = 3, Longitude = 4 };

        var merged = primary.MergeWith(fallback);

        Assert.Equal(3, merged.Latitude);
        Assert.Equal(4, merged.Longitude);
    }
}
