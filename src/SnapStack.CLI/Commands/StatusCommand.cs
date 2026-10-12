using Microsoft.EntityFrameworkCore;
using SnapStack.CLI.Infrastructure;
using SnapStack.Data;
using SnapStack.Data.Repositories;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SnapStack.CLI.Commands;

public class StatusCommand : AsyncCommand<DatabaseSettings>
{
    public override async Task<int> ExecuteAsync(CommandContext commandContext, DatabaseSettings settings, CancellationToken cancellationToken)
    {
        if (!File.Exists(settings.DatabasePath))
        {
            AnsiConsole.MarkupLine("[yellow]No database found.[/] Run [blue]import[/] first.");
            return 0;
        }

        var options = new DbContextOptionsBuilder<SnapStackDbContext>()
            .UseSqlite($"Data Source={settings.DatabasePath}")
            .Options;
        await using var db = new SnapStackDbContext(options);

        var summary = await new PhotoRepository(db).GetSummaryAsync(cancellationToken);
        SummaryRenderer.Render(summary);
        return 0;
    }
}
