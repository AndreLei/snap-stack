using SnapStack.CLI.Commands;
using Spectre.Console.Cli;

var app = new CommandApp();

app.Configure(config =>
{
    config.SetApplicationName("snap-stack");

    config.AddCommand<ImportCommand>("import")
        .WithDescription("Import photos from a Google Takeout export folder");

    config.AddCommand<StatusCommand>("status")
        .WithDescription("Show current processing status");
});

return await app.RunAsync(args);
