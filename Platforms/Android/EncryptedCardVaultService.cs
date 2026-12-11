using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Android.Database.Sqlite;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;
using SecureWallet.Interfaces;
using SecureWallet.Models;

namespace SecureWallet.Platforms.Android;

public sealed class EncryptedCardVaultService : ICardVaultService, IDocumentVault
{
    private const string LegacyAlias = "securewallet.vault.aes.v1";
    private const int MaxImageCiphertextBytes = 25 * 1024 * 1024 + 16;
    private const int ImageReadChunkBytes = 512 * 1024;
    private readonly SQLiteDatabase _database;
    private readonly object _gate = new();
    private byte[]? _dataKey;
    private bool _preparedMigration;
    private byte[]? _preparedWrappedKey;

    public EncryptedCardVaultService()
    {
        _database = SQLiteDatabase.OpenOrCreateDatabase(Path.Combine(FileSystem.AppDataDirectory, "vault.db"), null)!;
        _database.ExecSQL("CREATE TABLE IF NOT EXISTS cards (id TEXT PRIMARY KEY NOT NULL, nonce BLOB NOT NULL, ciphertext BLOB NOT NULL)");
        _database.ExecSQL("CREATE TABLE IF NOT EXISTS vault_key (id INTEGER PRIMARY KEY CHECK(id = 1), nonce BLOB NOT NULL, wrapped BLOB NOT NULL)");
        _database.ExecSQL("CREATE TABLE IF NOT EXISTS documents (id TEXT PRIMARY KEY NOT NULL, meta_nonce BLOB NOT NULL, meta_ciphertext BLOB NOT NULL, image_nonce BLOB NOT NULL, image_ciphertext BLOB NOT NULL)");
        EnsureThumbnailColumns();
    }

    private void EnsureThumbnailColumns()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var cursor = _database.RawQuery("PRAGMA table_info(documents)", null)!)
            while (cursor.MoveToNext()) names.Add(cursor.GetString(1)!);
        if (!names.Contains("thumb_nonce")) _database.ExecSQL("ALTER TABLE documents ADD COLUMN thumb_nonce BLOB");
        if (!names.Contains("thumb_ciphertext")) _database.ExecSQL("ALTER TABLE documents ADD COLUMN thumb_ciphertext BLOB");
    }

    // The returned cipher must be authenticated by BiometricPrompt before CompleteUnlock.
    public Cipher PrepareUnlock()
    {
        lock (_gate)
        {
            ClearKey();
            using var versionCursor = _database.RawQuery("PRAGMA user_version", null)!;
            if (!versionCursor.MoveToFirst()) throw new InvalidOperationException("Vault version unavailable.");
            var version = versionCursor.GetInt(0);
            if (version != 0 && version != 2) throw new InvalidOperationException("Unsupported vault version.");
            using var cursor = _database.RawQuery("SELECT nonce, wrapped FROM vault_key WHERE id = 1", null)!;
            var hasWrappedKey = cursor.MoveToFirst();
            if ((version == 2) != hasWrappedKey) throw new InvalidOperationException("Vault key metadata is inconsistent.");
            _preparedMigration = version == 0;
            _preparedWrappedKey = hasWrappedKey ? cursor.GetBlob(1) : null;
            var protector = new AuthenticatedKeyProtector(hasWrappedKey);
            return hasWrappedKey ? protector.PrepareUnwrap(cursor.GetBlob(0)!) : protector.PrepareWrap();
        }
    }

    public void CompleteUnlock(Cipher authenticatedCipher)
    {
        lock (_gate)
        {
            ClearKey();
            if (_preparedMigration)
            {
                var key = RandomNumberGenerator.GetBytes(32);
                try
                {
                    var wrapped = authenticatedCipher.DoFinal(key)!;
                    var nonce = authenticatedCipher.GetIV()!;
                    MigrateLegacyVault(key, nonce, wrapped);
                    _dataKey = key;
                    key = null!;
                }
                finally { if (key != null) CryptographicOperations.ZeroMemory(key); }
            }
            else
            {
                if (_preparedWrappedKey == null) throw new InvalidOperationException("No authenticated unlock is pending.");
                var key = authenticatedCipher.DoFinal(_preparedWrappedKey)!;
                if (key.Length != 32) { CryptographicOperations.ZeroMemory(key); throw new InvalidOperationException("Invalid vault key."); }
                _dataKey = key;
            }
            _preparedWrappedKey = null;
            _preparedMigration = false;
        }
    }

    public void Lock() { lock (_gate) { ClearKey(); } }

    private void ClearKey()
    {
        if (_dataKey != null) CryptographicOperations.ZeroMemory(_dataKey);
        _dataKey = null;
    }

    private byte[] GetDataKey() => _dataKey ?? throw new InvalidOperationException("The vault is locked.");

    private void MigrateLegacyVault(byte[] key, byte[] nonce, byte[] wrapped)
    {
        // All row updates and the version marker commit together, so interrupted migration
        // leaves the legacy database intact. The legacy Keystore alias is never deleted.
        _database.BeginTransaction();
        try
        {
            using var cursor = _database.RawQuery("SELECT id, nonce, ciphertext FROM cards", null)!;
            IKey? legacyKey = null;
            if (cursor.MoveToFirst())
            {
                var store = KeyStore.GetInstance("AndroidKeyStore")!;
                store.Load(null);
                legacyKey = store.GetKey(LegacyAlias, null) ?? throw new InvalidOperationException("Legacy vault key unavailable.");
                do
                {
                    var id = cursor.GetString(0)!;
                    using var cipher = Cipher.GetInstance("AES/GCM/NoPadding")!;
                    using var parameters = new GCMParameterSpec(128, cursor.GetBlob(1));
                    cipher.Init(Javax.Crypto.CipherMode.DecryptMode, legacyKey, parameters);
                    cipher.UpdateAAD(Encoding.UTF8.GetBytes(id));
                    var plaintext = cipher.DoFinal(cursor.GetBlob(2))!;
                    try
                    {
                        var card = JsonSerializer.Deserialize(plaintext, VaultJsonContext.Default.VaultCard) ?? throw new InvalidOperationException("Invalid legacy card.");
                        if (card.Id != id) throw new InvalidOperationException("Invalid legacy card identity.");
                        using var values = EncryptRecord(key, id, plaintext);
                        if (_database.Update("cards", values, "id = ?", [id]) != 1) throw new InvalidOperationException("Migration failed.");
                    }
                    finally { CryptographicOperations.ZeroMemory(plaintext); }
                } while (cursor.MoveToNext());
            }
            using var metadata = new global::Android.Content.ContentValues();
            metadata.Put("id", 1); metadata.Put("nonce", nonce); metadata.Put("wrapped", wrapped);
            _database.InsertOrThrow("vault_key", null, metadata);
            _database.ExecSQL("PRAGMA user_version = 2");
            _database.SetTransactionSuccessful();
        }
        finally { _database.EndTransaction(); }
    }

    private static global::Android.Content.ContentValues EncryptRecord(byte[] key, string id, byte[] plaintext)
    {
        var nonce = RandomNumberGenerator.GetBytes(12);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(key, 16);
        aes.Encrypt(nonce, plaintext, ciphertext, tag, Encoding.UTF8.GetBytes(id));
        var combined = new byte[ciphertext.Length + tag.Length];
        Buffer.BlockCopy(ciphertext, 0, combined, 0, ciphertext.Length);
        Buffer.BlockCopy(tag, 0, combined, ciphertext.Length, tag.Length);
        var values = new global::Android.Content.ContentValues();
        values.Put("nonce", nonce); values.Put("ciphertext", combined);
        return values;
    }

    private static byte[] DecryptRecord(byte[] key, string id, byte[] nonce, byte[] combined)
    {
        if (combined.Length < 16) throw new CryptographicException("Invalid vault record.");
        var plaintext = new byte[combined.Length - 16];
        try
        {
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(nonce, combined.AsSpan(0, plaintext.Length), combined.AsSpan(plaintext.Length), plaintext, Encoding.UTF8.GetBytes(id));
            return plaintext;
        }
        catch { CryptographicOperations.ZeroMemory(plaintext); throw; }
    }

    public Task<IReadOnlyList<VaultDocument>> GetDocumentsAsync()
    {
        VaultSession.RequireUnlocked();
        lock (_gate)
        {
            var result = new List<VaultDocument>();
            using var cursor = _database.RawQuery("SELECT id, meta_nonce, meta_ciphertext, thumb_nonce, thumb_ciphertext FROM documents ORDER BY rowid DESC", null)!;
            while (cursor.MoveToNext())
            {
                var id = cursor.GetString(0)!;
                var bytes = DecryptRecord(GetDataKey(), id + ":meta", cursor.GetBlob(1)!, cursor.GetBlob(2)!);
                try
                {
                    var doc = JsonSerializer.Deserialize(bytes, VaultJsonContext.Default.VaultDocument) ?? throw new InvalidOperationException("Invalid document.");
                    if (doc.Id != id) throw new InvalidOperationException("Invalid document identity.");
                    if (!cursor.IsNull(3) && !cursor.IsNull(4))
                        doc.Thumbnail = DecryptRecord(GetDataKey(), id + ":thumb", cursor.GetBlob(3)!, cursor.GetBlob(4)!);
                    else if (doc.IsImage)
                    {
                        // Compatibility with documents saved before previews were added.
                        var image = ReadImage(id);
                        try { doc.Thumbnail = CreateThumbnail(image); }
                        finally { CryptographicOperations.ZeroMemory(image); }
                    }
                    result.Add(doc);
                }
                finally { CryptographicOperations.ZeroMemory(bytes); }
            }
            return Task.FromResult<IReadOnlyList<VaultDocument>>(result);
        }
    }

    public Task SaveAsync(VaultDocument document, byte[] image)
    {
        VaultSession.RequireUnlocked();
        lock (_gate)
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(document, VaultJsonContext.Default.VaultDocument);
            byte[]? thumbnail = null;
            try
            {
                if (document.IsImage)
                {
                    thumbnail = CreateThumbnail(image);
                    if (thumbnail == null) throw new InvalidDataException("This photo couldn't be opened. Try another image.");
                }
                using var meta = EncryptRecord(GetDataKey(), document.Id + ":meta", bytes);
                using var photo = EncryptRecord(GetDataKey(), document.Id + ":image", image);
                using var values = new global::Android.Content.ContentValues();
                values.Put("id", document.Id);
                values.Put("meta_nonce", meta.GetAsByteArray("nonce"));
                values.Put("meta_ciphertext", meta.GetAsByteArray("ciphertext"));
                values.Put("image_nonce", photo.GetAsByteArray("nonce"));
                values.Put("image_ciphertext", photo.GetAsByteArray("ciphertext"));
                if (thumbnail != null)
                {
                    using var preview = EncryptRecord(GetDataKey(), document.Id + ":thumb", thumbnail);
                    values.Put("thumb_nonce", preview.GetAsByteArray("nonce"));
                    values.Put("thumb_ciphertext", preview.GetAsByteArray("ciphertext"));
                }
                _database.BeginTransaction();
                try
                {
                    _database.InsertOrThrow("documents", null, values);
                    var restored = ReadImage(document.Id);
                    try { if (!CryptographicOperations.FixedTimeEquals(image, restored)) throw new CryptographicException("Document verification failed."); }
                    finally { CryptographicOperations.ZeroMemory(restored); }
                    _database.SetTransactionSuccessful();
                }
                finally { _database.EndTransaction(); }
            }
            finally { CryptographicOperations.ZeroMemory(bytes); if (thumbnail != null) CryptographicOperations.ZeroMemory(thumbnail); }
            return Task.CompletedTask;
        }
    }

    private static byte[]? CreateThumbnail(byte[] image)
    {
        try
        {
            using var bounds = new global::Android.Graphics.BitmapFactory.Options { InJustDecodeBounds = true };
            global::Android.Graphics.BitmapFactory.DecodeByteArray(image, 0, image.Length, bounds);
            if (bounds.OutWidth <= 0 || bounds.OutHeight <= 0) return null;
            var sample = 1;
            while (Math.Max(bounds.OutWidth, bounds.OutHeight) / sample > 512) sample *= 2;
            using var options = new global::Android.Graphics.BitmapFactory.Options { InSampleSize = sample };
            using var bitmap = global::Android.Graphics.BitmapFactory.DecodeByteArray(image, 0, image.Length, options);
            if (bitmap == null) return null;
            using var output = new MemoryStream();
            return bitmap.Compress(global::Android.Graphics.Bitmap.CompressFormat.Jpeg!, 80, output) ? output.ToArray() : null;
        }
        catch (Exception) { return null; }
    }

    public Task<byte[]> GetImageAsync(string id)
    {
        VaultSession.RequireUnlocked();
        lock (_gate)
        {
            return Task.FromResult(ReadImage(id));
        }
    }

    private byte[] ReadImage(string id)
    {
        byte[] nonce;
        int length;
        using (var cursor = _database.RawQuery("SELECT image_nonce, length(image_ciphertext) FROM documents WHERE id = ?", [id])!)
        {
            if (!cursor.MoveToFirst()) throw new InvalidOperationException("Document not found.");
            nonce = cursor.GetBlob(0)!;
            length = cursor.GetInt(1);
        }
        if (length < 16 || length > MaxImageCiphertextBytes) throw new CryptographicException("Invalid image size.");
        var ciphertext = new byte[length];
        for (var offset = 0; offset < length; offset += ImageReadChunkBytes)
        {
            using var cursor = _database.RawQuery("SELECT substr(image_ciphertext, ?, ?) FROM documents WHERE id = ?",
                [(offset + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), ImageReadChunkBytes.ToString(System.Globalization.CultureInfo.InvariantCulture), id])!;
            if (!cursor.MoveToFirst()) throw new InvalidOperationException("Document not found.");
            var chunk = cursor.GetBlob(0) ?? throw new InvalidOperationException("Document data unavailable.");
            var expected = Math.Min(ImageReadChunkBytes, length - offset);
            if (chunk.Length != expected) throw new CryptographicException("Invalid image data.");
            Buffer.BlockCopy(chunk, 0, ciphertext, offset, expected);
        }
        return DecryptRecord(GetDataKey(), id + ":image", nonce, ciphertext);
    }

    public Task RenameAsync(VaultDocument document, string name)
    {
        VaultSession.RequireUnlocked();
        lock (_gate)
        {
            var renamed = new VaultDocument { Id = document.Id, Name = name, CreatedAt = document.CreatedAt, ContentType = document.ContentType, OriginalFileName = document.OriginalFileName };
            var bytes = JsonSerializer.SerializeToUtf8Bytes(renamed, VaultJsonContext.Default.VaultDocument);
            try
            {
                using var encrypted = EncryptRecord(GetDataKey(), document.Id + ":meta", bytes);
                using var values = new global::Android.Content.ContentValues();
                values.Put("meta_nonce", encrypted.GetAsByteArray("nonce"));
                values.Put("meta_ciphertext", encrypted.GetAsByteArray("ciphertext"));
                if (_database.Update("documents", values, "id = ?", [document.Id]) != 1) throw new InvalidOperationException("Document not found.");
                document.Name = name;
            }
            finally { CryptographicOperations.ZeroMemory(bytes); }
            return Task.CompletedTask;
        }
    }

    public Task DeleteAsync(string id)
    {
        VaultSession.RequireUnlocked();
        lock (_gate) { _ = GetDataKey(); if (_database.Delete("documents", "id = ?", [id]) != 1) throw new InvalidOperationException("Document not found."); }
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<VaultCard>> GetCardsAsync()
    {
        VaultSession.RequireUnlocked();
        lock (_gate)
        {
            var key = GetDataKey();
            var cards = new List<VaultCard>();
            using var cursor = _database.RawQuery("SELECT id, nonce, ciphertext FROM cards ORDER BY rowid", null)!;
            while (cursor.MoveToNext())
            {
                var id = cursor.GetString(0)!;
                var nonce = cursor.GetBlob(1)!;
                var combined = cursor.GetBlob(2)!;
                if (combined.Length < 16) throw new CryptographicException("Invalid vault record.");
                var plaintext = new byte[combined.Length - 16];
                try
                {
                    using var aes = new AesGcm(key, 16);
                    aes.Decrypt(nonce, combined.AsSpan(0, plaintext.Length), combined.AsSpan(plaintext.Length), plaintext, Encoding.UTF8.GetBytes(id));
                    var card = JsonSerializer.Deserialize(plaintext, VaultJsonContext.Default.VaultCard) ?? throw new InvalidOperationException("Invalid encrypted card.");
                    if (card.Id != id) throw new InvalidOperationException("Invalid encrypted card identity.");
                    cards.Add(card);
                }
                finally { CryptographicOperations.ZeroMemory(plaintext); }
            }
            return Task.FromResult<IReadOnlyList<VaultCard>>(cards);
        }
    }

    public void Save(VaultCard card, VaultCard? original = null)
    {
        VaultSession.RequireUnlocked();
        if (original != null && original.Id != card.Id) throw new InvalidOperationException("Card identity cannot change.");
        lock (_gate)
        {
            var plaintext = JsonSerializer.SerializeToUtf8Bytes(card, VaultJsonContext.Default.VaultCard);
            try
            {
                using var values = EncryptRecord(GetDataKey(), card.Id, plaintext);
                values.Put("id", card.Id);
                if (original == null) _database.InsertOrThrow("cards", null, values);
                else if (_database.Update("cards", values, "id = ?", [card.Id]) != 1) throw new InvalidOperationException("Card no longer exists.");
            }
            finally { CryptographicOperations.ZeroMemory(plaintext); }
        }
    }

    public void Delete(VaultCard card)
    {
        VaultSession.RequireUnlocked();
        lock (_gate) { _ = GetDataKey(); if (_database.Delete("cards", "id = ?", [card.Id]) != 1) throw new InvalidOperationException("Card no longer exists."); }
    }
}
