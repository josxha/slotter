using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Slotter.Backups;

/// <summary>
/// Password encryption of backup files (format "SLOTTERENC" version 1, documented for operators):
/// header = magic (10 bytes ASCII), version (1 byte), KDF id (1 byte, 1 = PBKDF2-HMAC-SHA256 over the UTF-8 bytes of the
/// password in Unicode normalization form C), iterations (4 bytes big-endian),
/// salt (16 bytes), chunk size (4 bytes big-endian), nonce prefix (8 bytes); then chunks of up to chunk size plaintext bytes,
/// each AES-256-GCM encrypted with nonce = prefix + 4-byte big-endian chunk index and associated data = header + final flag (1 byte),
/// stored as ciphertext followed by the 16-byte tag. The last chunk has the final flag 1 and may be empty.
/// </summary>
public static class BackupEncryption
{
    public const int MinPasswordLength = 12;
    public const int Iterations = 600_000;
    public const int ChunkSize = 64 * 1024;

    private static readonly byte[] Magic = "SLOTTERENC"u8.ToArray();
    private const byte Version = 1;
    private const byte KdfPbkdf2Sha256 = 1;
    private const int SaltSize = 16;
    private const int PrefixSize = 8;
    private const int TagSize = 16;
    private const int HeaderSize = 10 + 1 + 1 + 4 + SaltSize + 4 + PrefixSize;

    /// <summary>True if the stream starts with the envelope's magic bytes; the position is restored.</summary>
    public static bool IsEncrypted(Stream input)
    {
        var start = input.Position;
        var buffer = new byte[Magic.Length];
        var read = input.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        input.Position = start;
        return read == Magic.Length && buffer.AsSpan().SequenceEqual(Magic);
    }

    public static async Task EncryptAsync(Stream input, Stream output, string password, CancellationToken ct, int iterations = Iterations)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var prefix = RandomNumberGenerator.GetBytes(PrefixSize);
        var header = new byte[HeaderSize];
        Magic.CopyTo(header, 0);
        header[10] = Version;
        header[11] = KdfPbkdf2Sha256;
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(12), iterations);
        salt.CopyTo(header, 16);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(32), ChunkSize);
        prefix.CopyTo(header, 36);
        await output.WriteAsync(header, ct);

        using var aes = new AesGcm(DeriveKey(password, salt, iterations), TagSize);
        var current = new byte[ChunkSize];
        var next = new byte[ChunkSize];
        var currentLength = await input.ReadAtLeastAsync(current, ChunkSize, throwOnEndOfStream: false, ct);
        var cipher = new byte[ChunkSize + TagSize];
        for (uint index = 0; ; index++)
        {
            // Look ahead one chunk to know whether this one is the last.
            var nextLength = currentLength == ChunkSize ? await input.ReadAtLeastAsync(next, ChunkSize, throwOnEndOfStream: false, ct) : 0;
            var final = nextLength == 0;
            aes.Encrypt(Nonce(prefix, index), current.AsSpan(0, currentLength), cipher.AsSpan(0, currentLength),
                cipher.AsSpan(currentLength, TagSize), Associated(header, final));
            await output.WriteAsync(cipher.AsMemory(0, currentLength + TagSize), ct);
            if (final)
            {
                return;
            }

            (current, next) = (next, current);
            currentLength = nextLength;
        }
    }

    /// <summary>Decrypts and checks every chunk; throws <see cref="BackupFormatException"/> with <see cref="BackupProblem.WrongPassword"/> otherwise.</summary>
    public static async Task DecryptAsync(Stream input, Stream output, string password, CancellationToken ct)
    {
        var header = new byte[HeaderSize];
        if (await input.ReadAtLeastAsync(header, HeaderSize, throwOnEndOfStream: false, ct) != HeaderSize
            || !header.AsSpan(0, 10).SequenceEqual(Magic) || header[10] != Version || header[11] != KdfPbkdf2Sha256)
        {
            throw WrongPassword();
        }

        var iterations = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(12));
        var chunkSize = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(32));
        if (iterations is < 1 or > 10_000_000 || chunkSize is < 1 or > 16 * 1024 * 1024)
        {
            throw WrongPassword();
        }

        var salt = header.AsSpan(16, SaltSize).ToArray();
        var prefix = header.AsSpan(36, PrefixSize).ToArray();
        using var aes = new AesGcm(DeriveKey(password, salt, iterations), TagSize);
        var current = new byte[chunkSize + TagSize];
        var next = new byte[chunkSize + TagSize];
        var plain = new byte[chunkSize];
        var currentLength = await input.ReadAtLeastAsync(current, current.Length, throwOnEndOfStream: false, ct);
        for (uint index = 0; ; index++)
        {
            if (currentLength < TagSize)
            {
                throw WrongPassword();
            }

            var nextLength = currentLength == current.Length ? await input.ReadAtLeastAsync(next, next.Length, throwOnEndOfStream: false, ct) : 0;
            var final = nextLength == 0;
            var length = currentLength - TagSize;
            try
            {
                aes.Decrypt(Nonce(prefix, index), current.AsSpan(0, length), current.AsSpan(length, TagSize), plain.AsSpan(0, length),
                    Associated(header, final));
            }
            catch (AuthenticationTagMismatchException)
            {
                throw WrongPassword();
            }

            await output.WriteAsync(plain.AsMemory(0, length), ct);
            if (final)
            {
                return;
            }

            (current, next) = (next, current);
            currentLength = nextLength;
        }
    }

    private static byte[] DeriveKey(string password, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password.Normalize(NormalizationForm.FormC)), salt, iterations, HashAlgorithmName.SHA256, 32);

    private static byte[] Nonce(byte[] prefix, uint index)
    {
        var nonce = new byte[12];
        prefix.CopyTo(nonce, 0);
        BinaryPrimitives.WriteUInt32BigEndian(nonce.AsSpan(8), index);
        return nonce;
    }

    private static byte[] Associated(byte[] header, bool final)
    {
        var data = new byte[header.Length + 1];
        header.CopyTo(data, 0);
        data[^1] = final ? (byte)1 : (byte)0;
        return data;
    }

    private static BackupFormatException WrongPassword() => new(BackupProblem.WrongPassword, "Wrong password or damaged file.");
}
