using System.Security.Cryptography;

namespace SnapStack.Import.Hashing;

public static class FileHasher
{
    private const int BufferSize = 1024 * 1024;

    public static async Task<string> ComputeHashAsync(string filePath, CancellationToken ct = default)
    {
        await using var stream = new FileStream(
            filePath, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        var hashBytes = await SHA256.HashDataAsync(stream, ct);
        return Convert.ToHexStringLower(hashBytes);
    }
}
