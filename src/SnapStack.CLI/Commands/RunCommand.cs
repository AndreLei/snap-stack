using System.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using SnapStack.CLI.Infrastructure;
using SnapStack.Core.Configuration;
using SnapStack.Core.Geocoding;
using SnapStack.Core.Pipeline;
using SnapStack.Deduplicate;
using SnapStack.Export;
using SnapStack.Import;
using SnapStack.Import.Metadata;
using SnapStack.Organize;
using SnapStack.Organize.Geocoding;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SnapStack.CLI.Commands;

public class RunCommand : AsyncCommand<RunCommand.Settings>
{
    private const string DefaultInputFolder = "input";
    private static readonly string DefaultGeoNamesPath = Path.Combine("data", "geonames", "cities15000.txt");

    public class Settings : PipelineSettings
    {
        [CommandOption("--input <PATH>")]
        [Description("Folder with the extracted Google Takeout archives (default: input)")]
        [DefaultValue(DefaultInputFolder)]
        public string InputPath { get; set; } = DefaultInputFolder;

        [CommandOption("--output <PATH>")]
        [Description("Folder for the organized photos. Without it every run gets its own folder, runs/<date_time>/, holding the album, the database and the log")]
        public string? OutputPath { get; set; }

        [CommandOption("--geonames <PATH>")]
        [Description("Path to GeoNames cities15000.txt (default: data/geonames/cities15000.txt when it exists)")]
        public string? GeoNamesPath { get; set; }

        [CommandOption("--strategy <NAME>")]
        [Description("Album folders: 'date' (2024/2024-03-15 Barcelona, default) or 'country-city' (ES/Barcelona/2024-03-15)")]
        [DefaultValue(GroupingStrategies.Date)]
        public string Strategy { get; set; } = GroupingStrategies.Date;

        [CommandOption("--threshold <VALUE>")]
        [Description("Max Hamming distance for perceptual similarity (0-64, default 10)")]
        [DefaultValue(10)]
        public int Threshold { get; set; } = 10;

        [CommandOption("--min-sharpness <VALUE>")]
        [Description("Photos scoring below this are exported to _rejected/blurry (0 disables the blur filter)")]
        [DefaultValue(SnapStackOptions.DefaultMinSharpness)]
        public double MinSharpness { get; set; } = SnapStackOptions.DefaultMinSharpness;

        [CommandOption("--min-long-edge <PIXELS>")]
        [Description("Photos whose longer side is smaller are exported to _rejected/small (0 disables the size filter)")]
        [DefaultValue(SnapStackOptions.DefaultMinLongEdge)]
        public int MinLongEdge { get; set; } = SnapStackOptions.DefaultMinLongEdge;

        [CommandOption("--link")]
        [Description("Create hard links instead of copies: no extra disk space, but output must be on the same drive as the photos, and editing an exported file edits the original")]
        [DefaultValue(false)]
        public bool Link { get; set; }

        public override ValidationResult Validate()
        {
            if (!Directory.Exists(InputPath))
                return ValidationResult.Error($"Input directory not found: {InputPath}");
            if (OutputPath is not null && IsSameOrInside(InputPath, OutputPath))
                return ValidationResult.Error("--output must not be the photo folder itself or a folder containing it");
            if (GeoNamesPath is not null && !File.Exists(GeoNamesPath))
                return ValidationResult.Error($"GeoNames file not found: {GeoNamesPath}");
            if (Threshold is < 0 or > 64)
                return ValidationResult.Error("--threshold must be between 0 and 64");
            if (MinSharpness < 0)
                return ValidationResult.Error("--min-sharpness must not be negative");
            if (MinLongEdge < 0)
                return ValidationResult.Error("--min-long-edge must not be negative");
            if (!GroupingStrategies.IsKnown(Strategy))
                return ValidationResult.Error($"--strategy must be one of: {GroupingStrategies.Names}");
            return base.Validate();
        }
    }

    private static bool IsSameOrInside(string path, string folder)
    {
        var separator = Path.DirectorySeparatorChar;
        var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) + separator;
        var fullFolder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + separator;
        return fullPath.StartsWith(fullFolder, StringComparison.OrdinalIgnoreCase);
    }

    public override async Task<int> ExecuteAsync(CommandContext commandContext, Settings settings, CancellationToken cancellationToken)
    {
        if (settings.OutputPath is null)
            UseNewRunFolder(settings);

        var geoNamesPath = settings.GeoNamesPath ?? (File.Exists(DefaultGeoNamesPath) ? DefaultGeoNamesPath : null);
        IReverseGeocoder? geocoder = geoNamesPath is null
            ? null
            : await GeoNamesGeocoder.LoadAsync(geoNamesPath, cancellationToken);

        await using var host = await PipelineHost.CreateAsync(settings, services =>
        {
            // Order matters: earlier readers win field by field (Takeout JSON over EXIF).
            services.AddSingleton<IMetadataReader>(new TakeoutJsonReader(settings.InputPath));
            services.AddSingleton<IMetadataReader, ExifMetadataReader>();
            services.AddSingleton(GroupingStrategies.Create(settings.Strategy));
            if (geocoder is not null)
                services.AddSingleton(geocoder);
        }, cancellationToken);

        var options = settings.ToOptions();
        options.InputPath = settings.InputPath;
        options.OutputPath = settings.OutputPath!;
        options.SimilarityThreshold = settings.Threshold;
        options.MinSharpness = settings.MinSharpness;
        options.MinLongEdge = settings.MinLongEdge;
        options.LinkInsteadOfCopy = settings.Link;

        IPipelineStep[] steps = [new ImportStep(), new OrganizeStep(), new DeduplicateStep(), new ExportStep()];
        foreach (var step in steps)
        {
            var exitCode = await host.RunAsync(step, options, cancellationToken);
            if (exitCode != 0)
                return exitCode;
        }

        AnsiConsole.MarkupLineInterpolated($"Album: [green]{Path.GetFullPath(settings.OutputPath!)}[/]");
        return 0;
    }

    // A fresh folder per run keeps the results of different settings side by side. The database goes in with
    // the album unless --db names another place.
    private static void UseNewRunFolder(Settings settings)
    {
        var runFolder = Path.Combine("runs", DateTime.Now.ToString("yyyy-MM-dd_HHmmss"));
        Directory.CreateDirectory(runFolder);

        settings.OutputPath = Path.Combine(runFolder, "album");
        if (settings.DatabasePath == DatabaseSettings.DefaultDatabaseName)
            settings.DatabasePath = Path.Combine(runFolder, DatabaseSettings.DefaultDatabaseName);
    }
}
