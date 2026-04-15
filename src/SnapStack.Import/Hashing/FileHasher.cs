using System.Security.Cryptography;

namespace SnapStack.Import.Hashing;

public static class FileHasher
{
    public static async Task<string> ComputeHashAsync(string filePath, CancellationToken ct = default)
    {
        await using var stream = File.OpenRead(filePath);
        var hashBytes = await SHA256.HashDataAsync(stream, ct);
        return Convert.ToHexStringLower(hashBytes);
    }
}
