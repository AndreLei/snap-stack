using SnapStack.Core.Models;

namespace SnapStack.Export.Tests;

public class HighlightPickerTests
{
    [Fact]
    public void Pick_TakesSquareRootOfEachFolderRoundedUp()
    {
        var busyDay = Enumerable.Range(0, 25).Select(i => CreatePhoto(Path.Combine("2024", "2024-07-01 Pula"), $"{i:D2}.jpg"));
        var quietDay = Enumerable.Range(0, 2).Select(i => CreatePhoto(Path.Combine("2024", "2024-07-02"), $"{i}.jpg"));

        var picks = HighlightPicker.Pick([.. busyDay, .. quietDay]);

        Assert.Equal(5, picks.Count(p => p.OutputPath!.Contains("Pula")));
        Assert.Equal(2, picks.Count(p => p.OutputPath!.Contains("07-02")));
    }

    [Fact]
    public void Pick_PrefersMostViewedThenOpenEyesThenSharpest()
    {
        var folder = Path.Combine("2024", "2024-07-01");
        var viewed = CreatePhoto(folder, "viewed.jpg", views: 12);
        var openEyes = CreatePhoto(folder, "open.jpg", views: 3, facesEyesOpen: 2, sharpness: 100);
        var sharp = CreatePhoto(folder, "sharp.jpg", views: 3, sharpness: 900);
        var rest = Enumerable.Range(0, 6).Select(i => CreatePhoto(folder, $"rest{i}.jpg"));

        var picks = HighlightPicker.Pick([sharp, openEyes, viewed, .. rest]);

        Assert.Equal([viewed, openEyes, sharp], picks);
    }

    private static PhotoRecord CreatePhoto(string folder, string fileName, int? views = null, int facesEyesOpen = 0, double sharpness = 50) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = fileName,
        FileName = fileName,
        FileHash = fileName,
        OutputPath = Path.Combine(folder, fileName),
        Views = views,
        FacesEyesOpen = facesEyesOpen,
        FacesEyesClosed = 0,
        Sharpness = sharpness
    };
}
