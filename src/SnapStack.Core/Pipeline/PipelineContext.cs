using SnapStack.Core.Configuration;

namespace SnapStack.Core.Pipeline;

public class PipelineContext
{
    public required SnapStackOptions Options { get; init; }
    public required IServiceProvider Services { get; init; }
    public IProgress<PipelineProgress>? Progress { get; init; }
}
