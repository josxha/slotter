using System.Security.Cryptography;
using Slotter.Backups;

namespace Slotter.Tests.Backups;

public sealed class BackupEncryptionTests
{
    private const string Password = "correct horse battery";

    private static async Task<byte[]> EncryptAsync(byte[] plain)
    {
        var output = new MemoryStream();
        await BackupEncryption.EncryptAsync(new MemoryStream(plain), output, Password, default, iterations: 1000);
        return output.ToArray();
    }

    private static async Task<byte[]> DecryptAsync(byte[] cipher, string password = Password)
    {
        var output = new MemoryStream();
        await BackupEncryption.DecryptAsync(new MemoryStream(cipher), output, password, default);
        return output.ToArray();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(BackupEncryption.ChunkSize)]
    [InlineData(BackupEncryption.ChunkSize * 2 + 7)]
    public async Task Round_trip(int length)
    {
        var plain = RandomNumberGenerator.GetBytes(length);
        var cipher = await EncryptAsync(plain);
        Assert.True(BackupEncryption.IsEncrypted(new MemoryStream(cipher)));
        Assert.Equal(plain, await DecryptAsync(cipher));
    }

    [Fact]
    public async Task Wrong_password_is_rejected()
    {
        var cipher = await EncryptAsync([1, 2, 3]);
        var e = await Assert.ThrowsAsync<BackupFormatException>(() => DecryptAsync(cipher, "another password"));
        Assert.Equal(BackupProblem.WrongPassword, e.Problem);
        Assert.Equal("Wrong password or damaged file.", e.Message);
    }

    [Fact]
    public async Task Truncated_file_is_rejected()
    {
        var cipher = await EncryptAsync(RandomNumberGenerator.GetBytes(BackupEncryption.ChunkSize * 2 + 7));
        var truncated = cipher[..(cipher.Length - 7 - 16)];
        // The file now ends after a chunk that is not marked final.
        await Assert.ThrowsAsync<BackupFormatException>(() => DecryptAsync(truncated));
    }

    [Fact]
    public async Task Changed_byte_is_rejected()
    {
        var cipher = await EncryptAsync(RandomNumberGenerator.GetBytes(100));
        cipher[^20] ^= 1;
        await Assert.ThrowsAsync<BackupFormatException>(() => DecryptAsync(cipher));
        Assert.False(BackupEncryption.IsEncrypted(new MemoryStream([1, 2, 3])));
        await Assert.ThrowsAsync<BackupFormatException>(() => DecryptAsync([1, 2, 3]));
    }
}
