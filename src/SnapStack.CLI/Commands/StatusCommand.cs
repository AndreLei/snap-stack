using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SnapStack.Data;
using SnapStack.Data.Repositories;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SnapStack.CLI.Commands;

public class StatusCommand : AsyncCommand<StatusCommand.Settings>
{
    public class Settings : CommandSettings
    {
        [CommandOption("--db <PATH>")]
        [Description("Path to SQLite database file")]
        [DefaultValue("snapstack.db")]
        public string DatabasePath { get; set; } = "snapstack.db";
    }

    protected override async Task<int> ExecuteAsync(CommandContext commandContext, Settings settings, CancellationToken cancellationToken)
    {
        if (!File.Exists(settings.DatabasePath))
        {
            AnsiConsole.MarkupLine("[yellow]No database found.[/] Run [blue]import[/] first.");
            return 0;
        }

        var services = new ServiceCollection();
        services.AddDbContext<SnapStackDbContext>(opts =>
            opts.UseSqlite($"Data Source={settings.DatabasePath}"));
        services.AddScoped<IPhotoRepository, PhotoRepository>();
        await using var provider = services.BuildServiceProvider();

        using var scope = provider.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IPhotoRepository>();
        var counts = await repo.GetCountByStatusAsync();

        var table = new Table();
        table.AddColumn("Status");
        table.AddColumn(new TableColumn("Count").RightAligned());

        foreach (var (status, count) in counts.OrderBy(c => c.Key))
            table.AddRow(status.ToString(), count.ToString());

        table.AddRow("[bold]Total[/]", $"[bold]{counts.Values.Sum()}[/]");

        AnsiConsole.Write(table);
        return 0;
    }
}
