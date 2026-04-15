namespace SnapStack.Core.Pipeline;

public interface IPipelineStep
{
    string Name { get; }
    Task ExecuteAsync(PipelineContext context, CancellationToken ct);
}
