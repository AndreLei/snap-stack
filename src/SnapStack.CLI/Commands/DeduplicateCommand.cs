using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SnapStack.Core.Configuration;
using SnapStack.Core.Pipeline;
using SnapStack.Data;
using SnapStack.Data.Repositories;
using SnapStack.Deduplicate;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SnapStack.CLI.Commands;

public class DeduplicateCommand : AsyncCommand<DeduplicateCommand.Settings>
{
    public class Settings : CommandSettings
    {
        [CommandOption("--db <PATH>")]
        [Description("Path to SQLite database file")]
        [DefaultValue("snapstack.db")]
        public string DatabasePath { get; set; } = "snapstack.db";

        [CommandOption("--threshold <VALUE>")]
        [Description("Max Hamming distance for perceptual similarity (0-64, default 10)")]
        [DefaultValue(10)]
        public int Threshold { get; set; } = 10;

        [CommandOption("--verbose")]
        [Description("Enable verbose logging")]
        [DefaultValue(false)]
        public bool Verbose { get; set; }
    }

    protected override async Task<int> ExecuteAsync(CommandContext commandContext, Settings settings, CancellationToken cancellationToken)
    {
        await using var services = BuildServices(settings);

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

        var step = new DeduplicateStep();

        await AnsiConsole.Status()
            .StartAsync("Detecting duplicates...", async ctx =>
            {
                try
                {
                    await step.ExecuteAsync(context, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    AnsiConsole.MarkupLine($"[red]Error during deduplicate:[/] {ex.Message}");
                    throw;
                }
            });

        using var scope2 = services.CreateScope();
        var repo = scope2.ServiceProvider.GetRequiredService<IPhotoRepository>();
        var counts = await repo.GetCountByStatusAsync(cancellationToken);
        counts.TryGetValue(Core.Models.PhotoStatus.Deduplicated, out var deduplicated);

        AnsiConsole.MarkupLine($"[green]Deduplication complete.[/] {deduplicated} photos processed.");
        return 0;
    }

    private static ServiceProvider BuildServices(Settings settings)
    {
        var services = new ServiceCollection();

        services.AddDbContext<SnapStackDbContext>(opts =>
            opts.UseSqlite($"Data Source={settings.DatabasePath}"));

        services.AddScoped<IPhotoRepository, PhotoRepository>();

        return services.BuildServiceProvider();
    }
}
