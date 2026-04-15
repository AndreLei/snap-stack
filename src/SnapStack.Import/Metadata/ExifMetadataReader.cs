using MetadataExtractor;
using MetadataExtractor.Formats.Exif;

namespace SnapStack.Import.Metadata;

public class ExifMetadataReader : IMetadataReader
{
    public PhotoMetadata? Read(string imagePath)
    {
        try
        {
            var directories = ImageMetadataReader.ReadMetadata(imagePath);
            var date = ReadDate(directories);
            var (lat, lon) = ReadGps(directories);

            if (date is null && lat is null)
                return null;

            return new PhotoMetadata
            {
                DateTaken = date,
                Latitude = lat,
                Longitude = lon
            };
        }
        catch (Exception ex) when (ex is ImageProcessingException or IOException)
        {
            return null;
        }
    }

    private static DateTime? ReadDate(IReadOnlyList<MetadataExtractor.Directory> directories)
    {
        var subIfd = directories.OfType<ExifSubIfdDirectory>().FirstOrDefault();
        if (subIfd is null) return null;

        if (subIfd.TryGetDateTime(ExifDirectoryBase.TagDateTimeOriginal, out var date))
            return date;

        return null;
    }

    private static (double? lat, double? lon) ReadGps(IReadOnlyList<MetadataExtractor.Directory> directories)
    {
        var gps = directories.OfType<GpsDirectory>().FirstOrDefault();
        if (gps is null) return (null, null);

        var location = gps.GetGeoLocation();
        if (location is null) return (null, null);

        return (location.Value.Latitude, location.Value.Longitude);
    }
}
