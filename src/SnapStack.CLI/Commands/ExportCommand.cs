using System.ComponentModel;
using SnapStack.CLI.Infrastructure;
using SnapStack.Core.Configuration;
using SnapStack.Export;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SnapStack.CLI.Commands;

public class ExportCommand : AsyncCommand<ExportCommand.Settings>
{
    public class Settings : PipelineSettings
    {
        [CommandOption("--output <PATH>")]
        [Description("Folder to copy the organized photos into")]
        public required string OutputPath { get; set; }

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
            if (MinSharpness < 0)
                return ValidationResult.Error("--min-sharpness must not be negative");
            if (MinLongEdge < 0)
                return ValidationResult.Error("--min-long-edge must not be negative");
            return base.Validate();
        }
    }

    public override async Task<int> ExecuteAsync(CommandContext commandContext, Settings settings, CancellationToken cancellationToken)
    {
        await using var host = await PipelineHost.CreateAsync(settings, _ => { }, cancellationToken);

        var options = settings.ToOptions();
        options.OutputPath = settings.OutputPath;
        options.MinSharpness = settings.MinSharpness;
        options.MinLongEdge = settings.MinLongEdge;
        options.LinkInsteadOfCopy = settings.Link;

        return await host.RunAsync(new ExportStep(), options, cancellationToken);
    }
}
