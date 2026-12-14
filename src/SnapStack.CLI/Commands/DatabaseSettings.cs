using System.ComponentModel;
using Spectre.Console.Cli;

namespace SnapStack.CLI.Commands;

public class DatabaseSettings : CommandSettings
{
    [CommandOption("--db <PATH>")]
    [Description("Path to SQLite database file")]
    [DefaultValue(DefaultDatabaseName)]
    public string DatabasePath { get; set; } = DefaultDatabaseName;

    public const string DefaultDatabaseName = "snapstack.db";
}
