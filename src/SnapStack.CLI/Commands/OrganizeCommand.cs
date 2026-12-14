using System.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using SnapStack.CLI.Infrastructure;
using SnapStack.Core.Geocoding;
using SnapStack.Organize;
using SnapStack.Organize.Geocoding;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SnapStack.CLI.Commands;

public class OrganizeCommand : AsyncCommand<OrganizeCommand.Settings>
{
    public class Settings : PipelineSettings
    {
        [CommandOption("--geonames <PATH>")]
        [Description("Path to GeoNames cities15000.txt file")]
        public string? GeoNamesPath { get; set; }

        [CommandOption("--strategy <NAME>")]
        [Description("Album folders: 'date' (2024/2024-03-15 Barcelona, default) or 'country-city' (ES/Barcelona/2024-03-15)")]
        [DefaultValue(GroupingStrategies.Date)]
        public string Strategy { get; set; } = GroupingStrategies.Date;

        public override ValidationResult Validate()
        {
            if (GeoNamesPath is not null && !File.Exists(GeoNamesPath))
                return ValidationResult.Error($"GeoNames file not found: {GeoNamesPath}");
            if (!GroupingStrategies.IsKnown(Strategy))
                return ValidationResult.Error($"--strategy must be one of: {GroupingStrategies.Names}");
            return base.Validate();
        }
    }

    public override async Task<int> ExecuteAsync(CommandContext commandContext, Settings settings, CancellationToken cancellationToken)
    {
        IReverseGeocoder? geocoder = settings.GeoNamesPath is null
            ? null
            : await GeoNamesGeocoder.LoadAsync(settings.GeoNamesPath, cancellationToken);

        await using var host = await PipelineHost.CreateAsync(settings, services =>
        {
            services.AddSingleton(GroupingStrategies.Create(settings.Strategy));
            if (geocoder is not null)
                services.AddSingleton(geocoder);
        }, cancellationToken);

        return await host.RunAsync(new OrganizeStep(), settings.ToOptions(), cancellationToken);
    }
}
