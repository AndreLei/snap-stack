using SnapStack.Core.Models;

namespace SnapStack.Export.Tests;

public class NotAPhotoRulesTests
{
    [Theory]
    [InlineData("Screenshot_20230512-101500_Chrome.jpg", ExportOutcome.Screenshot)]
    [InlineData("FunPic_20210801_120000.jpg", ExportOutcome.Collage)]
    [InlineData("inCollage_20200101_101010.jpg", ExportOutcome.Collage)]
    [InlineData("IMG_20220703_101112-COLLAGE.jpg", ExportOutcome.Collage)]
    [InlineData("FB_IMG_1612345678901.jpg", ExportOutcome.SavedFromSocial)]
    [InlineData("Messenger_creation_8C1D.jpeg", ExportOutcome.SavedFromSocial)]
    public void Classify_KnownAppName_ReturnsOutcome(string fileName, ExportOutcome expected)
        => Assert.Equal(expected, NotAPhotoRules.Classify(fileName));

    [Theory]
    [InlineData("IMG_20230512_101500.jpg")]
    [InlineData("received_1234567890.jpeg")]
    [InlineData("PANO_20220801_101010.jpg")]
    [InlineData("IMG_20220703_101112-edited.jpg")]
    public void Classify_CameraOrSentPhoto_ReturnsNull(string fileName)
        => Assert.Null(NotAPhotoRules.Classify(fileName));
}
