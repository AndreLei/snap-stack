#:package Magick.NET-Q8-AnyCPU@15.0.0

// Builds a small Google-Takeout-shaped library out of a handful of source photos, with every case the
// pipeline has to handle: album copies (exact duplicates), a burst, messenger copies (re-saved later, or too
// small to print), blurry shots and a file without any metadata.
//
//   dotnet run samples/CreateDemoLibrary.cs -- <source-folder> <output-folder>

using System.Text.Json.Nodes;
using ImageMagick;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: dotnet run CreateDemoLibrary.cs -- <source-folder> <output-folder>");
    return 1;
}

var sources = Directory.GetFiles(args[0], "*.jpg").Order(StringComparer.Ordinal).ToArray();
if (sources.Length < 9)
{
    Console.Error.WriteLine($"Need at least 9 .jpg source photos in {args[0]}, found {sources.Length}.");
    return 1;
}

var root = Path.Combine(args[1], "Takeout", "Google Photos");
var year = Path.Combine(root, "Photos from 2024");
var album = Path.Combine(root, "Barcelona trip");
if (Directory.Exists(args[1]))
    Directory.Delete(args[1], recursive: true);
Directory.CreateDirectory(year);
Directory.CreateDirectory(album);

var barcelona = (Lat: 41.3874, Lon: 2.1686);
var ljubljana = (Lat: 46.0569, Lon: 14.5058);
var day1 = new DateTime(2024, 3, 15, 9, 0, 0, DateTimeKind.Utc);
var day2 = new DateTime(2024, 6, 1, 14, 0, 0, DateTimeKind.Utc);

// Barcelona: a three-shot burst (one of them shaken), two more scenes, one of them badly out of focus
// (shrunk to 60 px and blown up again; the blur filter only catches heavy blur).
Save(sources[0], "IMG_0001.jpg", day1, barcelona);
Save(sources[0], "IMG_0002.jpg", day1.AddSeconds(2), barcelona, image => Reframe(image, 1));
Save(sources[0], "IMG_0003.jpg", day1.AddSeconds(4), barcelona, image => { Reframe(image, 2); image.MotionBlur(0, 6, 20); });
Save(sources[1], "IMG_0004.jpg", day1.AddMinutes(30), barcelona);
Save(sources[2], "IMG_0005.jpg", day1.AddMinutes(45), barcelona, image => { var width = image.Width; image.Resize(60, 0); image.Resize(width, 0); });
Save(sources[3], "IMG_0006.jpg", day1.AddHours(3), barcelona);

// Ljubljana: three scenes, one with camera shake.
Save(sources[4], "IMG_0007.jpg", day2, ljubljana);
Save(sources[5], "IMG_0008.jpg", day2.AddMinutes(10), ljubljana, image => image.MotionBlur(0, 25, 45));
Save(sources[6], "IMG_0009.jpg", day2.AddMinutes(20), ljubljana);

// What a chat app leaves behind: a downsized, recompressed copy of IMG_0007 dated when it was shared (three days
// later, no GPS), and a preview-sized image too small to print.
Save(sources[4], "IMG-20240604-WA0003.jpg", day2.AddDays(3), location: null, image => image.Resize(1600, 0), quality: 60);
Save(sources[8], "IMG-20240604-WA0004.jpg", day2.AddDays(3).AddMinutes(1), location: null, image => image.Resize(640, 0), quality: 60);

// A phone screenshot: set aside by its file name.
Save(sources[8], "Screenshot_20240316-101500.jpg", day1.AddDays(1), location: null, image => image.Resize(new MagickGeometry(1080, 2400) { IgnoreAspectRatio = true }));

// No sidecar and no EXIF: lands in Undated.
Save(sources[7], "received_1029384756.jpg", takenUtc: null, location: null);

// Takeout stores album photos twice: once per year folder, once per album.
foreach (var name in new[] { "IMG_0001.jpg", "IMG_0004.jpg", "IMG_0006.jpg" })
{
    File.Copy(Path.Combine(year, name), Path.Combine(album, name));
    File.Copy(SidecarPath(Path.Combine(year, name)), SidecarPath(Path.Combine(album, name)));
}

Console.WriteLine($"Demo library written to {Path.GetFullPath(args[1])}");
return 0;

void Save(string source, string name, DateTime? takenUtc, (double Lat, double Lon)? location,
    Action<MagickImage>? edit = null, uint quality = 92)
{
    using var image = new MagickImage(source);
    image.Strip();
    edit?.Invoke(image);
    image.Quality = quality;

    var path = Path.Combine(year, name);
    image.Write(path);

    if (takenUtc is null) return;

    var sidecar = new JsonObject
    {
        ["title"] = name,
        ["photoTakenTime"] = new JsonObject { ["timestamp"] = new DateTimeOffset(takenUtc.Value).ToUnixTimeSeconds().ToString() },
        ["geoData"] = new JsonObject { ["latitude"] = location?.Lat ?? 0.0, ["longitude"] = location?.Lon ?? 0.0, ["altitude"] = 0.0 }
    };
    File.WriteAllText(SidecarPath(path), sidecar.ToJsonString());
}

// The next frame of a hand-held burst: the camera moved a little, so the framing shifts by a percent or two.
static void Reframe(MagickImage image, int step)
{
    var dx = (int)(image.Width * 0.01 * step);
    var dy = (int)(image.Height * 0.005 * step);
    var (width, height) = (image.Width, image.Height);
    image.Crop(new MagickGeometry(dx, dy, (uint)(width - 2 * dx), (uint)(height - 2 * dy)));
    image.ResetPage();
    image.Resize(new MagickGeometry(width, height) { IgnoreAspectRatio = true });
}

static string SidecarPath(string imagePath) => imagePath + ".supplemental-metadata.json";
