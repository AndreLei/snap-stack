namespace SnapStack.Core.Pipeline;

public class PipelineEngine
{
    private readonly IReadOnlyList<IPipelineStep> _steps;

    public PipelineEngine(IEnumerable<IPipelineStep> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        _steps = steps.ToList();
    }

    public async Task ExecuteAsync(PipelineContext context, CancellationToken ct)
    {
        foreach (var step in _steps)
        {
            ct.ThrowIfCancellationRequested();
            await step.ExecuteAsync(context, ct);
        }
    }
}
