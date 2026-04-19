using SnapStack.CLI.Commands;
using Spectre.Console.Cli;

var app = new CommandApp();

app.Configure(config =>
{
    config.SetApplicationName("snap-stack");

    config.AddCommand<ImportCommand>("import")
        .WithDescription("Import photos from a Google Takeout export folder");

    config.AddCommand<OrganizeCommand>("organize")
        .WithDescription("Organize imported photos into albums by location and date");

    config.AddCommand<DeduplicateCommand>("deduplicate")
        .WithDescription("Detect and group duplicate photos");

    config.AddCommand<StatusCommand>("status")
        .WithDescription("Show current processing status");
});

return await app.RunAsync(args);
