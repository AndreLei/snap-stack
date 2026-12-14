using SnapStack.Core.Models;

namespace SnapStack.Export.Tests;

public class ExportPlannerTests
{
    private const double MinSharpness = 100;
    private const int MinLongEdge = 1200;
    private static readonly string AlbumPath = Path.Combine("ES", "Barcelona", "2024-03-15", "photo.jpg");

    [Fact]
    public void Decide_SharpPreferredPhoto_IsKept()
        => Assert.Equal(ExportOutcome.Kept, ExportPlanner.Decide(CreatePhoto(sharpness: 400), MinSharpness, MinLongEdge));

    [Fact]
    public void Decide_PhotoBelowThreshold_IsBlurry()
        => Assert.Equal(ExportOutcome.Blurry, ExportPlanner.Decide(CreatePhoto(sharpness: 20), MinSharpness, MinLongEdge));

    [Fact]
    public void Decide_UnmeasuredPhoto_IsKept()
        => Assert.Equal(ExportOutcome.Kept, ExportPlanner.Decide(CreatePhoto(sharpness: null), MinSharpness, MinLongEdge));

    [Fact]
    public void Decide_ZeroThreshold_DisablesBlurFilter()
        => Assert.Equal(ExportOutcome.Kept, ExportPlanner.Decide(CreatePhoto(sharpness: 0), minSharpness: 0, MinLongEdge));

    [Fact]
    public void Decide_BlurrySimilarDuplicate_CountsAsSimilar()
        => Assert.Equal(ExportOutcome.Similar, ExportPlanner.Decide(CreatePhoto(sharpness: 20, DuplicateKind.Similar), MinSharpness, MinLongEdge));

    [Fact]
    public void Decide_ExactCopy_IsExactCopy()
        => Assert.Equal(ExportOutcome.ExactCopy, ExportPlanner.Decide(CreatePhoto(sharpness: 400, DuplicateKind.Exact), MinSharpness, MinLongEdge));

    [Fact]
    public void Decide_Screenshot_IsRejectedAsScreenshot()
    {
        var photo = CreatePhoto(sharpness: 400);
        photo.FileName = "Screenshot_20230512-101500.jpg";

        Assert.Equal(ExportOutcome.Screenshot, ExportPlanner.Decide(photo, MinSharpness, MinLongEdge));
    }

    [Fact]
    public void Decide_LongEdgeBelowMinimum_IsTooSmall()
    {
        var photo = CreatePhoto(sharpness: 400);
        (photo.Width, photo.Height) = (640, 1136);

        Assert.Equal(ExportOutcome.TooSmall, ExportPlanner.Decide(photo, MinSharpness, MinLongEdge));
    }

    [Fact]
    public void Decide_PortraitWithLongEdgeAtMinimum_IsKept()
    {
        var photo = CreatePhoto(sharpness: 400);
        (photo.Width, photo.Height) = (900, 1200);

        Assert.Equal(ExportOutcome.Kept, ExportPlanner.Decide(photo, MinSharpness, MinLongEdge));
    }

    [Fact]
    public void Decide_UnknownDimensions_IsKept()
    {
        var photo = CreatePhoto(sharpness: 400);
        (photo.Width, photo.Height) = (null, null);

        Assert.Equal(ExportOutcome.Kept, ExportPlanner.Decide(photo, MinSharpness, MinLongEdge));
    }

    [Fact]
    public void RelativePath_Kept_IsTheAlbumPath()
        => Assert.Equal(AlbumPath, ExportPlanner.RelativePath(ExportOutcome.Kept, AlbumPath));

    [Fact]
    public void RelativePath_Rejects_MirrorTheAlbumPathUnderRejected()
    {
        Assert.Equal(Path.Combine("_rejected", "blurry", AlbumPath), ExportPlanner.RelativePath(ExportOutcome.Blurry, AlbumPath));
        Assert.Equal(Path.Combine("_rejected", "similar", AlbumPath), ExportPlanner.RelativePath(ExportOutcome.Similar, AlbumPath));
        Assert.Equal(Path.Combine("_rejected", "small", AlbumPath), ExportPlanner.RelativePath(ExportOutcome.TooSmall, AlbumPath));
    }

    [Theory]
    [InlineData(ExportOutcome.ExactCopy)]
    [InlineData(ExportOutcome.None)]
    public void RelativePath_NothingWritten_IsNull(ExportOutcome outcome)
        => Assert.Null(ExportPlanner.RelativePath(outcome, AlbumPath));

    private static PhotoRecord CreatePhoto(double? sharpness, DuplicateKind kind = DuplicateKind.None) => new()
    {
        Id = Guid.NewGuid(),
        OriginalPath = @"C:\takeout\photo.jpg",
        FileName = "photo.jpg",
        FileHash = "hash",
        OutputPath = AlbumPath,
        Sharpness = sharpness,
        Width = 4000,
        Height = 3000,
        DuplicateKind = kind,
        IsPreferred = kind == DuplicateKind.None,
        Status = PhotoStatus.Deduplicated
    };
}
