using System.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using SnapStack.CLI.Infrastructure;
using SnapStack.Core.Geocoding;
using SnapStack.Organize;
using SnapStack.Organize.Geocoding;
using SnapStack.Organize.Grouping;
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

        public override ValidationResult Validate()
        {
            if (GeoNamesPath is not null && !File.Exists(GeoNamesPath))
                return ValidationResult.Error($"GeoNames file not found: {GeoNamesPath}");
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
            services.AddSingleton<IGroupingStrategy, CountryCityGroupingStrategy>();
            if (geocoder is not null)
                services.AddSingleton(geocoder);
        }, cancellationToken);

        return await host.RunAsync(new OrganizeStep(), settings.ToOptions(), cancellationToken);
    }
}
