using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SnapStack.Core.Configuration;
using SnapStack.Core.Pipeline;
using SnapStack.Data;
using SnapStack.Data.Repositories;
using SnapStack.Import;
using SnapStack.Import.Metadata;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SnapStack.CLI.Commands;

public class ImportCommand : AsyncCommand<ImportCommand.Settings>
{
    public class Settings : CommandSettings
    {
        [CommandOption("--input <PATH>")]
        [Description("Path to Google Takeout extracted folder")]
        public required string InputPath { get; set; }

        [CommandOption("--db <PATH>")]
        [Description("Path to SQLite database file")]
        [DefaultValue("snapstack.db")]
        public string DatabasePath { get; set; } = "snapstack.db";

        [CommandOption("--verbose")]
        [Description("Enable verbose logging")]
        [DefaultValue(false)]
        public bool Verbose { get; set; }
    }

    protected override async Task<int> ExecuteAsync(CommandContext commandContext, Settings settings, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(settings.InputPath))
        {
            AnsiConsole.MarkupLine($"[red]Error:[/] Input directory not found: {settings.InputPath}");
            return 1;
        }

        await using var services = BuildServices(settings);

        using (var scope = services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SnapStackDbContext>();
            await db.Database.EnsureCreatedAsync();
        }

        var options = new SnapStackOptions
        {
            DatabasePath = settings.DatabasePath,
            InputPath = settings.InputPath,
            Verbose = settings.Verbose
        };

        var context = new PipelineContext
        {
            Options = options,
            Services = services
        };

        var step = new ImportStep();

        await AnsiConsole.Status()
            .StartAsync("Importing photos...", async ctx =>
            {
                try
                {
                    await step.ExecuteAsync(context, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    AnsiConsole.MarkupLine($"[red]Error during import:[/] {ex.Message}");
                    throw;
                }
            });

        using var scope2 = services.CreateScope();
        var repo = scope2.ServiceProvider.GetRequiredService<IPhotoRepository>();
        var counts = await repo.GetCountByStatusAsync();
        var total = counts.Values.Sum();

        AnsiConsole.MarkupLine($"[green]Import complete.[/] {total} photos in database.");
        return 0;
    }

    private static ServiceProvider BuildServices(Settings settings)
    {
        var services = new ServiceCollection();

        services.AddDbContext<SnapStackDbContext>(opts =>
            opts.UseSqlite($"Data Source={settings.DatabasePath}"));

        services.AddScoped<IPhotoRepository, PhotoRepository>();
        services.AddSingleton<IMetadataReader, TakeoutJsonReader>();
        services.AddSingleton<IMetadataReader, ExifMetadataReader>();

        return services.BuildServiceProvider();
    }
}
