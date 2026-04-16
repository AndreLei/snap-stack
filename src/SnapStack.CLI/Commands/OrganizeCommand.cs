using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SnapStack.Core.Configuration;
using SnapStack.Core.Geocoding;
using SnapStack.Core.Pipeline;
using SnapStack.Data;
using SnapStack.Data.Repositories;
using SnapStack.Organize;
using SnapStack.Organize.Geocoding;
using SnapStack.Organize.Grouping;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SnapStack.CLI.Commands;

public class OrganizeCommand : AsyncCommand<OrganizeCommand.Settings>
{
    public class Settings : CommandSettings
    {
        [CommandOption("--db <PATH>")]
        [Description("Path to SQLite database file")]
        [DefaultValue("snapstack.db")]
        public string DatabasePath { get; set; } = "snapstack.db";

        [CommandOption("--geonames <PATH>")]
        [Description("Path to GeoNames cities15000.txt file")]
        public string? GeoNamesPath { get; set; }

        [CommandOption("--verbose")]
        [Description("Enable verbose logging")]
        [DefaultValue(false)]
        public bool Verbose { get; set; }
    }

    protected override async Task<int> ExecuteAsync(CommandContext commandContext, Settings settings, CancellationToken cancellationToken)
    {
        await using var services = await BuildServicesAsync(settings, cancellationToken);

        using (var scope = services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SnapStackDbContext>();
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        var options = new SnapStackOptions
        {
            DatabasePath = settings.DatabasePath,
            Verbose = settings.Verbose
        };

        var context = new PipelineContext
        {
            Options = options,
            Services = services
        };

        var step = new OrganizeStep();

        await AnsiConsole.Status()
            .StartAsync("Organizing photos...", async ctx =>
            {
                try
                {
                    await step.ExecuteAsync(context, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    AnsiConsole.MarkupLine($"[red]Error during organize:[/] {ex.Message}");
                    throw;
                }
            });

        using var scope2 = services.CreateScope();
        var repo = scope2.ServiceProvider.GetRequiredService<IPhotoRepository>();
        var counts = await repo.GetCountByStatusAsync(cancellationToken);
        counts.TryGetValue(Core.Models.PhotoStatus.Organized, out var organized);

        AnsiConsole.MarkupLine($"[green]Organize complete.[/] {organized} photos organized.");
        return 0;
    }

    private static async Task<ServiceProvider> BuildServicesAsync(Settings settings, CancellationToken ct)
    {
        var services = new ServiceCollection();

        services.AddDbContext<SnapStackDbContext>(opts =>
            opts.UseSqlite($"Data Source={settings.DatabasePath}"));

        services.AddScoped<IPhotoRepository, PhotoRepository>();
        services.AddSingleton<IGroupingStrategy, CountryCityGroupingStrategy>();

        if (settings.GeoNamesPath is not null && File.Exists(settings.GeoNamesPath))
        {
            var geocoder = await GeoNamesGeocoder.LoadAsync(settings.GeoNamesPath, ct);
            services.AddSingleton<IReverseGeocoder>(geocoder);
        }

        return services.BuildServiceProvider();
    }
}
