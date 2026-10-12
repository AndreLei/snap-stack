using System.Collections.Concurrent;
using SnapStack.Core.Pipeline;

namespace SnapStack.Core.Tests.Pipeline;

public class ParallelBatchRunnerTests
{
    [Fact]
    public async Task RunAsync_SavesEveryResultInBatches()
    {
        var items = Enumerable.Range(1, 25).ToList();
        var batches = new List<int[]>();

        await ParallelBatchRunner.RunAsync<int, string>(
            items,
            (i, _) => ValueTask.FromResult<string?>(i.ToString()),
            (batch, _) => { batches.Add(batch.Select(int.Parse).ToArray()); return Task.CompletedTask; },
            new ParallelBatchOptions("test", MaxParallelism: 4, BatchSize: 10),
            CancellationToken.None);

        Assert.Equal([10, 10, 5], batches.Select(b => b.Length));
        Assert.Equal(items, batches.SelectMany(b => b).Order());
    }

    [Fact]
    public async Task RunAsync_NullResults_AreNotSaved()
    {
        var saved = new List<string>();

        await ParallelBatchRunner.RunAsync<int, string>(
            Enumerable.Range(1, 10).ToList(),
            (i, _) => ValueTask.FromResult(i % 2 == 0 ? i.ToString() : null),
            (batch, _) => { saved.AddRange(batch); return Task.CompletedTask; },
            new ParallelBatchOptions("test", MaxParallelism: 2),
            CancellationToken.None);

        Assert.Equal(5, saved.Count);
    }

    [Fact]
    public async Task RunAsync_ReportsProgressUpToTotal()
    {
        var reports = new ConcurrentBag<PipelineProgress>();
        var progress = new InlineProgress(reports.Add);

        await ParallelBatchRunner.RunAsync<int, string>(
            Enumerable.Range(1, 7).ToList(),
            (i, _) => ValueTask.FromResult<string?>(i.ToString()),
            (_, _) => Task.CompletedTask,
            new ParallelBatchOptions("Hashing", MaxParallelism: 3, Progress: progress),
            CancellationToken.None);

        Assert.Equal(7, reports.Count);
        Assert.Contains(reports, r => r is { Activity: "Hashing", Completed: 7, Total: 7 });
    }

    [Fact]
    public async Task RunAsync_Cancelled_SavesCompletedWorkThenThrows()
    {
        using var cts = new CancellationTokenSource();
        var saved = new ConcurrentBag<int>();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ParallelBatchRunner.RunAsync<int, string>(
                Enumerable.Range(1, 1000).ToList(),
                async (i, ct) =>
                {
                    if (i == 20) await cts.CancelAsync();
                    await Task.Delay(1, ct);
                    return i.ToString();
                },
                (batch, _) => { foreach (var s in batch) saved.Add(int.Parse(s)); return Task.CompletedTask; },
                new ParallelBatchOptions("test", MaxParallelism: 1, BatchSize: 500),
                cts.Token));

        // Items finished before cancellation are flushed even though no batch was full.
        Assert.NotEmpty(saved);
        Assert.True(saved.Count < 1000);
    }

    [Fact]
    public async Task RunAsync_SaveFails_PropagatesAndStopsProducer()
    {
        var processed = 0;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ParallelBatchRunner.RunAsync<int, string>(
                Enumerable.Range(1, 10_000).ToList(),
                (i, _) => { Interlocked.Increment(ref processed); return ValueTask.FromResult<string?>(i.ToString()); },
                (_, _) => throw new InvalidOperationException("disk full"),
                new ParallelBatchOptions("test", MaxParallelism: 2, BatchSize: 10),
                CancellationToken.None));

        Assert.True(processed < 10_000);
    }

    private sealed class InlineProgress(Action<PipelineProgress> report) : IProgress<PipelineProgress>
    {
        public void Report(PipelineProgress value) => report(value);
    }
}
