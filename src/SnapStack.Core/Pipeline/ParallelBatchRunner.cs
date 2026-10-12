using System.Threading.Channels;

namespace SnapStack.Core.Pipeline;

public sealed record ParallelBatchOptions(
    string Activity,
    int MaxParallelism,
    int BatchSize = 500,
    IProgress<PipelineProgress>? Progress = null);

/// <summary>
/// Processes items in parallel and funnels results to a single writer that saves them in batches.
/// Keeps the (non thread-safe) persistence layer on one thread and checkpoints completed work, so a
/// crash or Ctrl+C mid-run only loses the items still in flight.
/// </summary>
public static class ParallelBatchRunner
{
    /// <param name="process">Per-item work; return null to skip saving the item.</param>
    /// <param name="saveBatch">Persists a batch. Invoked from a single thread.</param>
    public static async Task RunAsync<TIn, TOut>(
        IReadOnlyCollection<TIn> items,
        Func<TIn, CancellationToken, ValueTask<TOut?>> process,
        Func<IReadOnlyList<TOut>, CancellationToken, Task> saveBatch,
        ParallelBatchOptions options,
        CancellationToken ct)
        where TOut : class
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxParallelism, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.BatchSize, 1);

        using var producerCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var channel = Channel.CreateBounded<TOut?>(options.BatchSize * 2);
        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = options.MaxParallelism,
            CancellationToken = producerCts.Token
        };

        var producer = Task.Run(async () =>
        {
            try
            {
                await Parallel.ForEachAsync(items, parallelOptions, async (item, token) =>
                    await channel.Writer.WriteAsync(await process(item, token), token));
            }
            finally
            {
                channel.Writer.Complete();
            }
        }, CancellationToken.None);

        // Saves deliberately ignore cancellation: a short batch write is what makes Ctrl+C resumable.
        var batch = new List<TOut>(options.BatchSize);
        var completed = 0;
        try
        {
            await foreach (var result in channel.Reader.ReadAllAsync(CancellationToken.None))
            {
                completed++;
                if (result is not null)
                    batch.Add(result);

                if (batch.Count >= options.BatchSize)
                {
                    await saveBatch(batch, CancellationToken.None);
                    batch.Clear();
                }

                options.Progress?.Report(new PipelineProgress(options.Activity, completed, items.Count));
            }

            if (batch.Count > 0)
                await saveBatch(batch, CancellationToken.None);
        }
        catch
        {
            await producerCts.CancelAsync();
            await Task.WhenAny(producer);
            throw;
        }

        await producer;
    }
}
