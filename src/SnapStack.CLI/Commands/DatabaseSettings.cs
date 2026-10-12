using System.ComponentModel;
using Spectre.Console.Cli;

namespace SnapStack.CLI.Commands;

public class DatabaseSettings : CommandSettings
{
    [CommandOption("--db <PATH>")]
    [Description("Path to SQLite database file")]
    [DefaultValue("snapstack.db")]
    public string DatabasePath { get; set; } = "snapstack.db";
}
