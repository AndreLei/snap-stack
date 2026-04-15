namespace SnapStack.Import.Metadata;

public interface IMetadataReader
{
    PhotoMetadata? Read(string imagePath);
}
