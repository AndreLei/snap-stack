using SnapStack.Core.Models;
using SnapStack.Data.Repositories;
using Spectre.Console;

namespace SnapStack.CLI.Infrastructure;

public static class SummaryRenderer
{
    public static void Render(PhotoSummary summary)
    {
        var table = new Table();
        table.AddColumn("Status");
        table.AddColumn(new TableColumn("Count").RightAligned());

        foreach (var status in Enum.GetValues<PhotoStatus>().Where(s => summary.CountOf(s) > 0))
            table.AddRow(status.ToString(), summary.CountOf(status).ToString());

        table.AddRow("[bold]Total[/]", $"[bold]{summary.Total}[/]");
        table.AddEmptyRow();
        table.AddRow("Duplicate groups", summary.DuplicateGroups.ToString());
        table.AddRow("  Exact copies", summary.ExactDuplicates.ToString());
        table.AddRow("  Similar photos", summary.SimilarDuplicates.ToString());
        table.AddRow(summary.WithErrors > 0 ? "[yellow]Photos with errors[/]" : "Photos with errors", summary.WithErrors.ToString());

        if (summary.CountByOutcome.Count > 0)
        {
            table.AddEmptyRow();
            table.AddRow("[green]Exported to albums[/]", $"[green]{summary.CountOf(ExportOutcome.Kept)}[/]");
            table.AddRow("  Rejected: blurry", summary.CountOf(ExportOutcome.Blurry).ToString());
            table.AddRow("  Rejected: too small to print", summary.CountOf(ExportOutcome.TooSmall).ToString());
            table.AddRow("  Rejected: similar to a better shot", summary.CountOf(ExportOutcome.Similar).ToString());
            table.AddRow("  Rejected: screenshots", summary.CountOf(ExportOutcome.Screenshot).ToString());
            table.AddRow("  Rejected: collages", summary.CountOf(ExportOutcome.Collage).ToString());
            table.AddRow("  Rejected: saved from social media", summary.CountOf(ExportOutcome.SavedFromSocial).ToString());
            table.AddRow("  Skipped: exact copies", summary.CountOf(ExportOutcome.ExactCopy).ToString());
        }

        AnsiConsole.Write(table);
    }
}
