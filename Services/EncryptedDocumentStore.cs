using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SecureWallet.Interfaces;
using SecureWallet.Models;

namespace SecureWallet.Services;

// Platform-neutral encrypted file storage. The platform must supply a key only
// after authentication; this class does not create or persist the key.
internal sealed class EncryptedDocumentStore(string directory, Func<byte[]> getUnlockedKey) : IDocumentVault
{
    private static readonly byte[] Magic = "SWD1"u8.ToArray();
    private const int MaxFileBytes = 25 * 1024 * 1024;
    private const int MaxMetadataBytes = 64 * 1024;
    private readonly object _gate = new();

    private string PathFor(string id)
    {
        if (!Guid.TryParseExact(id, "N", out _)) throw new InvalidDataException("Invalid document ID.");
        return Path.Combine(directory, id + ".swd");
    }

    private (VaultDocument Document, byte[] Content) Read(string id)
    {
        var path = PathFor(id);
        var info = new FileInfo(path);
        if (info.Length < 32 || info.Length > MaxFileBytes + MaxMetadataBytes + 36)
            throw new InvalidDataException("Invalid encrypted document size.");
        var encrypted = File.ReadAllBytes(path);
        if (!encrypted.AsSpan(0, 4).SequenceEqual(Magic)) throw new InvalidDataException("Invalid document format.");
        var plaintext = new byte[encrypted.Length - 32];
        var key = getUnlockedKey();
        try
        {
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(encrypted.AsSpan(4, 12), encrypted.AsSpan(32), encrypted.AsSpan(16, 16), plaintext, Encoding.UTF8.GetBytes(id));
            var metaLength = BinaryPrimitives.ReadInt32BigEndian(plaintext.AsSpan(0, 4));
            if (metaLength <= 0 || metaLength > MaxMetadataBytes || metaLength > plaintext.Length - 4)
                throw new InvalidDataException("Invalid document metadata.");
            var document = JsonSerializer.Deserialize(plaintext.AsSpan(4, metaLength), VaultJsonContext.Default.VaultDocument)
                ?? throw new InvalidDataException("Invalid document metadata.");
            if (document.Id != id) throw new CryptographicException("Document identity mismatch.");
            return (document, plaintext.AsSpan(4 + metaLength).ToArray());
        }
        finally { CryptographicOperations.ZeroMemory(key); CryptographicOperations.ZeroMemory(plaintext); }
    }

    private void Write(VaultDocument document, byte[] content, bool replace)
    {
        var path = PathFor(document.Id);
        if (content.Length == 0 || content.Length > MaxFileBytes) throw new InvalidDataException("Invalid file size.");
        var meta = JsonSerializer.SerializeToUtf8Bytes(document, VaultJsonContext.Default.VaultDocument);
        if (meta.Length > MaxMetadataBytes) throw new InvalidDataException("Document metadata is too large.");
        var plaintext = new byte[4 + meta.Length + content.Length];
        var encrypted = new byte[32 + plaintext.Length];
        byte[]? key = null;
        string? temp = null;
        try
        {
            BinaryPrimitives.WriteInt32BigEndian(plaintext.AsSpan(0, 4), meta.Length);
            meta.CopyTo(plaintext, 4);
            content.CopyTo(plaintext, 4 + meta.Length);
            Magic.CopyTo(encrypted, 0);
            RandomNumberGenerator.Fill(encrypted.AsSpan(4, 12));
            key = getUnlockedKey();
            using (var aes = new AesGcm(key, 16))
                aes.Encrypt(encrypted.AsSpan(4, 12), plaintext, encrypted.AsSpan(32), encrypted.AsSpan(16, 16), Encoding.UTF8.GetBytes(document.Id));
            Directory.CreateDirectory(directory);
            temp = Path.Combine(directory, "." + Guid.NewGuid().ToString("N") + ".tmp");
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(encrypted);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, path, replace);
            temp = null;
        }
        finally
        {
            if (temp != null && File.Exists(temp)) File.Delete(temp);
            if (key != null) CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(meta);
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public Task<IReadOnlyList<VaultDocument>> GetDocumentsAsync()
    {
        lock (_gate)
        {
            // Access the key even for an empty vault, so locked sessions fail closed.
            var key = getUnlockedKey();
            CryptographicOperations.ZeroMemory(key);
            if (!Directory.Exists(directory)) return Task.FromResult<IReadOnlyList<VaultDocument>>([]);
            var documents = new List<VaultDocument>();
            foreach (var path in Directory.EnumerateFiles(directory, "*.swd"))
            {
                var id = Path.GetFileNameWithoutExtension(path);
                var (document, content) = Read(id);
                CryptographicOperations.ZeroMemory(content);
                documents.Add(document);
            }
            return Task.FromResult<IReadOnlyList<VaultDocument>>(documents.OrderByDescending(d => d.CreatedAt).ToList());
        }
    }

    public Task SaveAsync(VaultDocument document, byte[] image)
    {
        lock (_gate) Write(document, image, replace: false);
        return Task.CompletedTask;
    }

    public Task<byte[]> GetImageAsync(string id)
    {
        lock (_gate) return Task.FromResult(Read(id).Content);
    }

    public Task RenameAsync(VaultDocument document, string name)
    {
        lock (_gate)
        {
            var (saved, content) = Read(document.Id);
            try { saved.Name = name; Write(saved, content, replace: true); document.Name = name; }
            finally { CryptographicOperations.ZeroMemory(content); }
        }
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string id)
    {
        lock (_gate)
        {
            var (document, content) = Read(id);
            CryptographicOperations.ZeroMemory(content);
            File.Delete(PathFor(document.Id));
        }
        return Task.CompletedTask;
    }
}
