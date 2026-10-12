namespace SnapStack.Core.Pipeline;

public readonly record struct PipelineProgress(string Activity, int Completed, int Total);
