using System.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using SnapStack.CLI.Infrastructure;
using SnapStack.Import;
using SnapStack.Import.Metadata;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SnapStack.CLI.Commands;

public class ImportCommand : AsyncCommand<ImportCommand.Settings>
{
    public class Settings : PipelineSettings
    {
        [CommandOption("--input <PATH>")]
        [Description("Folder with the photos: an extracted Google Takeout export or any photo folder")]
        public required string InputPath { get; set; }

        public override ValidationResult Validate()
        {
            if (!Directory.Exists(InputPath))
                return ValidationResult.Error($"Input directory not found: {InputPath}");
            return base.Validate();
        }
    }

    public override async Task<int> ExecuteAsync(CommandContext commandContext, Settings settings, CancellationToken cancellationToken)
    {
        await using var host = await PipelineHost.CreateAsync(settings, services =>
        {
            // Order matters: earlier readers win field by field (Takeout JSON over EXIF).
            services.AddSingleton<IMetadataReader>(new TakeoutJsonReader(settings.InputPath));
            services.AddSingleton<IMetadataReader, ExifMetadataReader>();
        }, cancellationToken);

        var options = settings.ToOptions();
        options.InputPath = settings.InputPath;

        return await host.RunAsync(new ImportStep(), options, cancellationToken);
    }
}
