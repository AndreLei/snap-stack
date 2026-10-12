using System.Globalization;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using MetadataExtractor.Formats.Heif;
using MetadataExtractor.Formats.Jpeg;
using MetadataExtractor.Formats.Png;
using MetadataExtractor.Formats.WebP;

namespace SnapStack.Import.Metadata;

public class ExifMetadataReader : IMetadataReader
{
    public PhotoMetadata? Read(string imagePath)
    {
        try
        {
            var directories = ImageMetadataReader.ReadMetadata(imagePath);
            var (local, utc) = ReadDate(directories);
            var (lat, lon) = ReadGps(directories);
            var (width, height) = ReadDimensions(directories);

            if (local is null && lat is null && width is null)
                return null;

            return new PhotoMetadata
            {
                DateTaken = local,
                DateTakenUtc = utc,
                Latitude = lat,
                Longitude = lon,
                Width = width,
                Height = height
            };
        }
        catch (Exception ex) when (ex is ImageProcessingException or IOException)
        {
            return null;
        }
    }

    private static (DateTime? Local, DateTime? Utc) ReadDate(IReadOnlyList<MetadataExtractor.Directory> directories)
    {
        var subIfd = directories.OfType<ExifSubIfdDirectory>().FirstOrDefault();
        if (subIfd is null || !subIfd.TryGetDateTime(ExifDirectoryBase.TagDateTimeOriginal, out var local))
            return (null, null);

        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        var offset = ParseOffset(subIfd.GetString(ExifDirectoryBase.TagTimeZoneOriginal));
        DateTime? utc = offset.HasValue ? DateTime.SpecifyKind(local - offset.Value, DateTimeKind.Utc) : null;

        return (local, utc);
    }

    /// <summary>Parses EXIF OffsetTimeOriginal values such as "+02:00" or "-05:30".</summary>
    private static TimeSpan? ParseOffset(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;

        var trimmed = value.Trim();
        var sign = trimmed[0] switch { '-' => -1, '+' => 1, _ => 0 };
        if (sign == 0) return null;

        return TimeSpan.TryParseExact(trimmed[1..], @"hh\:mm", CultureInfo.InvariantCulture, out var span)
            ? sign * span
            : null;
    }

    private static (double? lat, double? lon) ReadGps(IReadOnlyList<MetadataExtractor.Directory> directories)
    {
        var gps = directories.OfType<GpsDirectory>().FirstOrDefault();
        if (gps is null) return (null, null);

        var location = gps.GetGeoLocation();
        if (location is null) return (null, null);

        return (location.Value.Latitude, location.Value.Longitude);
    }

    // HEIC files carry several image-property entries (thumbnail, tiles, primary); the largest is the real image.
    private static (int? Width, int? Height) ReadDimensions(IReadOnlyList<MetadataExtractor.Directory> directories)
    {
        var candidates = directories.Select(d => d switch
        {
            ExifSubIfdDirectory => ReadPair(d, ExifDirectoryBase.TagExifImageWidth, ExifDirectoryBase.TagExifImageHeight),
            JpegDirectory => ReadPair(d, JpegDirectory.TagImageWidth, JpegDirectory.TagImageHeight),
            PngDirectory => ReadPair(d, PngDirectory.TagImageWidth, PngDirectory.TagImageHeight),
            WebPDirectory => ReadPair(d, WebPDirectory.TagImageWidth, WebPDirectory.TagImageHeight),
            HeicImagePropertiesDirectory => ReadPair(d, HeicImagePropertiesDirectory.TagImageWidth, HeicImagePropertiesDirectory.TagImageHeight),
            _ => null
        });

        var largest = candidates
            .OfType<(int Width, int Height)>()
            .OrderByDescending(c => (long)c.Width * c.Height)
            .FirstOrDefault();

        return largest == default ? (null, null) : (largest.Width, largest.Height);
    }

    private static (int Width, int Height)? ReadPair(MetadataExtractor.Directory directory, int widthTag, int heightTag)
        => directory.TryGetInt32(widthTag, out var width) && directory.TryGetInt32(heightTag, out var height) && width > 0 && height > 0
            ? (width, height)
            : null;
}
