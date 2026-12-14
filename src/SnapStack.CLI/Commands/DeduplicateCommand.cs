using System.ComponentModel;
using SnapStack.CLI.Infrastructure;
using SnapStack.Core.Configuration;
using SnapStack.Deduplicate;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SnapStack.CLI.Commands;

public class DeduplicateCommand : AsyncCommand<DeduplicateCommand.Settings>
{
    public class Settings : PipelineSettings
    {
        [CommandOption("--threshold <VALUE>")]
        [Description("Max Hamming distance for perceptual similarity (0-64, default 10)")]
        [DefaultValue(10)]
        public int Threshold { get; set; } = 10;

        [CommandOption("--min-sharpness <VALUE>")]
        [Description("Blur cutoff used by export; a shot below it is only kept when its whole group is below it. Pass the same value to export")]
        [DefaultValue(SnapStackOptions.DefaultMinSharpness)]
        public double MinSharpness { get; set; } = SnapStackOptions.DefaultMinSharpness;

        public override ValidationResult Validate()
        {
            if (Threshold is < 0 or > 64)
                return ValidationResult.Error("--threshold must be between 0 and 64");
            if (MinSharpness < 0)
                return ValidationResult.Error("--min-sharpness must not be negative");
            return base.Validate();
        }
    }

    public override async Task<int> ExecuteAsync(CommandContext commandContext, Settings settings, CancellationToken cancellationToken)
    {
        await using var host = await PipelineHost.CreateAsync(settings, _ => { }, cancellationToken);

        var options = settings.ToOptions();
        options.SimilarityThreshold = settings.Threshold;
        options.MinSharpness = settings.MinSharpness;

        return await host.RunAsync(new DeduplicateStep(), options, cancellationToken);
    }
}
