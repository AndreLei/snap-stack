using SnapStack.Core.Configuration;
using SnapStack.Core.Pipeline;
using Microsoft.Extensions.DependencyInjection;

namespace SnapStack.Core.Tests.Pipeline;

public class PipelineEngineTests
{
    [Fact]
    public async Task ExecuteAsync_RunsStepsInOrder()
    {
        var executionOrder = new List<string>();
        var steps = new IPipelineStep[]
        {
            new FakeStep("Step1", executionOrder),
            new FakeStep("Step2", executionOrder),
            new FakeStep("Step3", executionOrder)
        };
        var engine = new PipelineEngine(steps);
        var context = CreateContext();

        await engine.ExecuteAsync(context, CancellationToken.None);

        Assert.Equal(["Step1", "Step2", "Step3"], executionOrder);
    }

    [Fact]
    public async Task ExecuteAsync_StopsOnCancellation()
    {
        var executionOrder = new List<string>();
        var cts = new CancellationTokenSource();
        var steps = new IPipelineStep[]
        {
            new FakeStep("Step1", executionOrder, onExecute: () => cts.Cancel()),
            new FakeStep("Step2", executionOrder)
        };
        var engine = new PipelineEngine(steps);
        var context = CreateContext();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => engine.ExecuteAsync(context, cts.Token));

        Assert.Equal(["Step1"], executionOrder);
    }

    [Fact]
    public async Task ExecuteAsync_PropagatesStepException()
    {
        var steps = new IPipelineStep[]
        {
            new FakeStep("Boom", [], onExecute: () => throw new InvalidOperationException("test error"))
        };
        var engine = new PipelineEngine(steps);
        var context = CreateContext();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => engine.ExecuteAsync(context, CancellationToken.None));
        Assert.Equal("test error", ex.Message);
    }

    [Fact]
    public async Task ExecuteAsync_WithNoSteps_CompletesWithoutError()
    {
        var engine = new PipelineEngine([]);
        var context = CreateContext();

        await engine.ExecuteAsync(context, CancellationToken.None);
        // No exception = pass
    }

    private static PipelineContext CreateContext()
    {
        var services = new ServiceCollection().BuildServiceProvider();
        return new PipelineContext
        {
            Options = new SnapStackOptions { DatabasePath = ":memory:" },
            Services = services
        };
    }

    private class FakeStep(string name, List<string> log, Action? onExecute = null) : IPipelineStep
    {
        public string Name => name;

        public Task ExecuteAsync(PipelineContext context, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            log.Add(name);
            onExecute?.Invoke();
            return Task.CompletedTask;
        }
    }
}
