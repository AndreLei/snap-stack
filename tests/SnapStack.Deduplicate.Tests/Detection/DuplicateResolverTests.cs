using SnapStack.Core.Models;
using SnapStack.Deduplicate.Detection;

namespace SnapStack.Deduplicate.Tests.Detection;

public class DuplicateResolverTests
{
    [Fact]
    public void Resolve_PrefersLargerFileSize()
    {
        var small = CreatePhoto("small.jpg", fileSize: 100_000);
        var large = CreatePhoto("large.jpg", fileSize: 500_000);

        DuplicateResolver.Resolve([small, large]);

        Assert.True(large.IsPreferred);
        Assert.False(small.IsPreferred);
    }

    [Fact]
    public void Resolve_PrefersHigherResolutionOverFileSize()
    {
        var bigFile = CreatePhoto("big.jpg", fileSize: 900_000, width: 1920, height: 1080);
        var highRes = CreatePhoto("hires.jpg", fileSize: 400_000, width: 4032, height: 3024);

        DuplicateResolver.Resolve([bigFile, highRes]);

        Assert.True(highRes.IsPreferred);
    }

    [Fact]
    public void Resolve_SameResolution_PrefersSharperOverLargerFile()
    {
        var shaken = CreatePhoto("burst_1.jpg", fileSize: 900_000, width: 4032, height: 3024);
        shaken.Sharpness = 40;
        var sharp = CreatePhoto("burst_2.jpg", fileSize: 400_000, width: 4032, height: 3024);
        sharp.Sharpness = 500;

        DuplicateResolver.Resolve([shaken, sharp]);

        Assert.True(sharp.IsPreferred);
    }

    [Fact]
    public void Resolve_SameResolution_PrefersFacesEyesOpenOverSharper()
    {
        var blink = CreatePhoto("burst_1.jpg", fileSize: 400_000, width: 4032, height: 3024);
        blink.Sharpness = 500;
        (blink.FacesEyesOpen, blink.FacesEyesClosed) = (1, 1);
        var open = CreatePhoto("burst_2.jpg", fileSize: 400_000, width: 4032, height: 3024);
        open.Sharpness = 300;
        (open.FacesEyesOpen, open.FacesEyesClosed) = (2, 0);

        DuplicateResolver.Resolve([blink, open]);

        Assert.True(open.IsPreferred);
    }

    [Fact]
    public void Resolve_SameResolution_PrefersShotWithMoreFacesShowingEyes()
    {
        var turnedAway = CreatePhoto("burst_1.jpg", fileSize: 400_000, width: 4032, height: 3024);
        (turnedAway.FacesEyesOpen, turnedAway.FacesEyesClosed) = (1, 0);
        var everyone = CreatePhoto("burst_2.jpg", fileSize: 400_000, width: 4032, height: 3024);
        (everyone.FacesEyesOpen, everyone.FacesEyesClosed) = (2, 0);

        DuplicateResolver.Resolve([turnedAway, everyone]);

        Assert.True(everyone.IsPreferred);
    }

    [Fact]
    public void Resolve_HigherResolution_WinsOverFacesEyesOpen()
    {
        // A re-save of the same moment has the same eyes; resolution must still pick the original over it.
        var original = CreatePhoto("original.jpg", fileSize: 400_000, width: 4032, height: 3024);
        (original.FacesEyesOpen, original.FacesEyesClosed) = (0, 1);
        var smaller = CreatePhoto("smaller.jpg", fileSize: 100_000, width: 1600, height: 1200);
        (smaller.FacesEyesOpen, smaller.FacesEyesClosed) = (1, 0);

        DuplicateResolver.Resolve([original, smaller]);

        Assert.True(original.IsPreferred);
    }

    [Fact]
    public void Resolve_KeeperWouldBeRejectedAsBlurry_PrefersShotAboveCutoff()
    {
        var blurryOpenEyes = CreatePhoto("burst_1.jpg", fileSize: 400_000, width: 4032, height: 3024);
        (blurryOpenEyes.Sharpness, blurryOpenEyes.FacesEyesOpen) = (5, 1);
        var sharp = CreatePhoto("burst_2.jpg", fileSize: 400_000, width: 4032, height: 3024);
        (sharp.Sharpness, sharp.FacesEyesOpen) = (300, 0);

        DuplicateResolver.Resolve([blurryOpenEyes, sharp], minSharpness: 8);

        Assert.True(sharp.IsPreferred);
    }

    [Fact]
    public void Resolve_UnknownSharpness_IsNotTreatedAsBlurry()
    {
        var unmeasured = CreatePhoto("original.jpg", fileSize: 400_000, width: 4032, height: 3024);
        var smaller = CreatePhoto("smaller.jpg", fileSize: 100_000, width: 1600, height: 1200);
        smaller.Sharpness = 300;

        DuplicateResolver.Resolve([unmeasured, smaller], minSharpness: 8);

        Assert.True(unmeasured.IsPreferred);
    }

    [Fact]
    public void Resolve_EqualSize_PrefersEarlierFilename()
    {
        var a = CreatePhoto("a_photo.jpg", fileSize: 100_000);
        var b = CreatePhoto("b_photo.jpg", fileSize: 100_000);

        DuplicateResolver.Resolve([b, a]);

        Assert.True(a.IsPreferred);
        Assert.False(b.IsPreferred);
    }

    [Fact]
    public void Resolve_SinglePhoto_IsPreferred()
    {
        var photo = CreatePhoto("only.jpg", fileSize: 100_000);

        DuplicateResolver.Resolve([photo]);

        Assert.True(photo.IsPreferred);
        Assert.Equal(DuplicateKind.None, photo.DuplicateKind);
    }

    [Fact]
    public void Resolve_SetsGroupIdOnAllAndReturnsIt()
    {
        var a = CreatePhoto("a.jpg", fileSize: 100_000);
        var b = CreatePhoto("b.jpg", fileSize: 200_000);

        var groupId = DuplicateResolver.Resolve([a, b]);

        Assert.Equal(groupId, a.DuplicateGroupId);
        Assert.Equal(groupId, b.DuplicateGroupId);
    }

    [Fact]
    public void Resolve_ByteIdenticalCopyOfBetterPhoto_IsExact()
    {
        var keep = CreatePhoto("a_keep.jpg", fileSize: 200_000);
        var copy = CreatePhoto("b_copy.jpg", fileSize: 200_000);
        copy.FileHash = keep.FileHash;
        var resave = CreatePhoto("resave.jpg", fileSize: 100_000);
        var resaveCopy = CreatePhoto("resave_copy.jpg", fileSize: 100_000);
        resaveCopy.FileHash = resave.FileHash;

        DuplicateResolver.Resolve([resaveCopy, copy, resave, keep]);

        Assert.Equal(DuplicateKind.None, keep.DuplicateKind);
        Assert.Equal(DuplicateKind.Exact, copy.DuplicateKind);
        Assert.Equal(DuplicateKind.Similar, resave.DuplicateKind);
        Assert.Equal(DuplicateKind.Exact, resaveCopy.DuplicateKind);
    }

    [Fact]
    public void Resolve_DifferentFiles_NonPreferredIsSimilar()
    {
        var keep = CreatePhoto("keep.jpg", fileSize: 200_000);
        var other = CreatePhoto("other.jpg", fileSize: 100_000);

        DuplicateResolver.Resolve([keep, other]);

        Assert.Equal(DuplicateKind.None, keep.DuplicateKind);
        Assert.Equal(DuplicateKind.Similar, other.DuplicateKind);
    }

    private static PhotoRecord CreatePhoto(string fileName, long fileSize, int? width = null, int? height = null) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = $"/test/{fileName}",
        FileName = fileName,
        FileHash = Guid.NewGuid().ToString(),
        FileSize = fileSize,
        Width = width,
        Height = height,
        Status = PhotoStatus.Organized
    };
}
