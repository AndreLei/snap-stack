using SnapStack.Core.Models;

namespace SnapStack.Data.Repositories;

public sealed record PhotoSummary(
    IReadOnlyDictionary<PhotoStatus, int> CountByStatus,
    int WithErrors,
    int DuplicateGroups,
    int ExactDuplicates,
    int SimilarDuplicates)
{
    public int Total => CountByStatus.Values.Sum();

    public int CountOf(PhotoStatus status) => CountByStatus.GetValueOrDefault(status);
}
