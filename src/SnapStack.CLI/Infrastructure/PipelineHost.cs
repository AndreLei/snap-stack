using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SnapStack.CLI.Commands;
using SnapStack.Core.Configuration;
using SnapStack.Core.Pipeline;
using SnapStack.Data;
using SnapStack.Data.Repositories;
using Spectre.Console;

namespace SnapStack.CLI.Infrastructure;

/// <summary>Composition root shared by the pipeline commands: DI, database, logging and progress display.</summary>
public sealed class PipelineHost : IAsyncDisposable
{
    private readonly ServiceProvider _services;
    private readonly FileLoggerProvider _log;

    private PipelineHost(ServiceProvider services, FileLoggerProvider log)
    {
        _services = services;
        _log = log;
    }

    public static async Task<PipelineHost> CreateAsync(
        PipelineSettings settings, Action<IServiceCollection> configureServices, CancellationToken ct)
    {
        var log = new FileLoggerProvider(
            Path.ChangeExtension(settings.DatabasePath, ".log"),
            settings.Verbose ? LogLevel.Information : LogLevel.Warning);

        var services = new ServiceCollection();
        services.AddLogging(builder => builder
            .SetMinimumLevel(LogLevel.Trace)
            .AddFilter("Microsoft", LogLevel.Warning)
            .AddProvider(log));
        services.AddDbContext<SnapStackDbContext>(opts => opts.UseSqlite($"Data Source={settings.DatabasePath}"));
        services.AddScoped<IPhotoRepository, PhotoRepository>();
        configureServices(services);

        var provider = services.BuildServiceProvider();
        using (var scope = provider.CreateScope())
            await scope.ServiceProvider.GetRequiredService<SnapStackDbContext>().InitializeAsync(ct);

        return new PipelineHost(provider, log);
    }

    public async Task<int> RunAsync(IPipelineStep step, SnapStackOptions options, CancellationToken ct)
    {
        var logger = _services.GetRequiredService<ILogger<PipelineHost>>();
        logger.LogInformation("{Step} started", step.Name);

        try
        {
            await AnsiConsole.Progress()
                .Columns(new TaskDescriptionColumn(), new ProgressBarColumn(), new PercentageColumn(),
                    new RemainingTimeColumn(), new SpinnerColumn())
                .StartAsync(async display =>
                {
                    using var scope = _services.CreateScope();
                    var context = new PipelineContext
                    {
                        Options = options,
                        Services = scope.ServiceProvider,
                        Progress = new ProgressDisplay(display)
                    };
                    await step.ExecuteAsync(context, ct);
                });
        }
        catch (OperationCanceledException)
        {
            AnsiConsole.MarkupLine($"[yellow]{step.Name} cancelled.[/] Completed work is saved; re-run to resume.");
            return 130;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "{Step} failed", step.Name);
            AnsiConsole.MarkupLineInterpolated($"[red]{step.Name} failed:[/] {ex.Message}");
            return 1;
        }

        logger.LogInformation("{Step} finished", step.Name);
        AnsiConsole.MarkupLine($"[green]{step.Name} complete.[/]");
        await PrintSummaryAsync(ct);
        return 0;
    }

    private async Task PrintSummaryAsync(CancellationToken ct)
    {
        using var scope = _services.CreateScope();
        var summary = await scope.ServiceProvider.GetRequiredService<IPhotoRepository>().GetSummaryAsync(ct);
        SummaryRenderer.Render(summary);

        if (_log.WarningCount > 0)
            AnsiConsole.MarkupLineInterpolated($"[yellow]{_log.WarningCount} warnings[/] — see {_log.FilePath}");
    }

    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        _log.Dispose();
    }

    /// <summary>Maps step progress onto Spectre tasks, one bar per activity. Reports arrive from worker threads.</summary>
    private sealed class ProgressDisplay(ProgressContext display) : IProgress<PipelineProgress>
    {
        private readonly Dictionary<string, ProgressTask> _tasks = new();
        private readonly Lock _lock = new();

        public void Report(PipelineProgress value)
        {
            lock (_lock)
            {
                if (!_tasks.TryGetValue(value.Activity, out var task))
                    _tasks[value.Activity] = task = display.AddTask(value.Activity);

                task.MaxValue = Math.Max(value.Total, 1);
                task.Value = value.Completed;
            }
        }
    }
}
