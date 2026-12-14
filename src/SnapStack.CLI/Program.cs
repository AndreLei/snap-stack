using SnapStack.CLI.Commands;
using Spectre.Console.Cli;

var app = new CommandApp();

app.Configure(config =>
{
    config.SetApplicationName("snap-stack");

    config.AddCommand<ImportCommand>("import")
        .WithDescription("Import photos from a folder (a Google Takeout export or any photo folder)");

    config.AddCommand<OrganizeCommand>("organize")
        .WithDescription("Assign every photo its album folder (by date and place) and file name");

    config.AddCommand<DeduplicateCommand>("deduplicate")
        .WithDescription("Group copies, re-saves and bursts, and pick the best shot of each group");

    config.AddCommand<ExportCommand>("export")
        .WithDescription("Write the album, _highlights and _rejected into the output folder");

    config.AddCommand<RunCommand>("run")
        .WithDescription("Run the full pipeline: import, organize, deduplicate, export");

    config.AddCommand<StatusCommand>("status")
        .WithDescription("Show current processing status");
});

return await app.RunAsync(args);
