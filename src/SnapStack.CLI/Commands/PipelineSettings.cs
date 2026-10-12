using System.ComponentModel;
using SnapStack.Core.Configuration;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SnapStack.CLI.Commands;

public class PipelineSettings : DatabaseSettings
{
    [CommandOption("--verbose")]
    [Description("Also write informational messages to the log file")]
    [DefaultValue(false)]
    public bool Verbose { get; set; }

    [CommandOption("--parallel <N>")]
    [Description("Max photos processed concurrently (default: CPU count)")]
    public int? Parallel { get; set; }

    public override ValidationResult Validate()
        => Parallel is < 1
            ? ValidationResult.Error("--parallel must be at least 1")
            : ValidationResult.Success();

    public SnapStackOptions ToOptions() => new()
    {
        DatabasePath = DatabasePath,
        Verbose = Verbose,
        MaxParallelism = Parallel ?? Environment.ProcessorCount
    };
}
