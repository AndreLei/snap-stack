using SnapStack.Import.Hashing;

namespace SnapStack.Import.Tests;

public class FileHasherTests : IDisposable
{
    private readonly string _tempDir;

    public FileHasherTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"snapstack_test_{Guid.NewGuid()}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task ComputeHashAsync_ReturnsDeterministicHash()
    {
        var path = Path.Combine(_tempDir, "test.bin");
        await File.WriteAllBytesAsync(path, [1, 2, 3, 4, 5]);

        var hash1 = await FileHasher.ComputeHashAsync(path);
        var hash2 = await FileHasher.ComputeHashAsync(path);

        Assert.Equal(hash1, hash2);
        Assert.NotEmpty(hash1);
    }

    [Fact]
    public async Task ComputeHashAsync_DifferentContentProducesDifferentHash()
    {
        var path1 = Path.Combine(_tempDir, "a.bin");
        var path2 = Path.Combine(_tempDir, "b.bin");
        await File.WriteAllBytesAsync(path1, [1, 2, 3]);
        await File.WriteAllBytesAsync(path2, [4, 5, 6]);

        var hash1 = await FileHasher.ComputeHashAsync(path1);
        var hash2 = await FileHasher.ComputeHashAsync(path2);

        Assert.NotEqual(hash1, hash2);
    }

    [Fact]
    public async Task ComputeHashAsync_SameContentDifferentFileName_ProducesSameHash()
    {
        var path1 = Path.Combine(_tempDir, "copy1.bin");
        var path2 = Path.Combine(_tempDir, "copy2.bin");
        var content = new byte[] { 10, 20, 30, 40 };
        await File.WriteAllBytesAsync(path1, content);
        await File.WriteAllBytesAsync(path2, content);

        var hash1 = await FileHasher.ComputeHashAsync(path1);
        var hash2 = await FileHasher.ComputeHashAsync(path2);

        Assert.Equal(hash1, hash2);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
