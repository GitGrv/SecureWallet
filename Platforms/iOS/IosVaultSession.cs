using System.Security.Cryptography;
using Foundation;

namespace SecureWallet.Platforms.iOS;

internal static class IosVaultSession
{
    private static readonly object Gate = new();
    private static byte[]? _key;
    private static int _generation;
    public static event Action<bool>? Changed;
    public static string DirectoryPath => Path.Combine(FileSystem.AppDataDirectory, "document-vault");
    public static bool IsUnlocked { get { lock (Gate) return _key != null; } }

    public static async Task UnlockAsync()
    {
        int generation;
        lock (Gate) generation = _generation;
        var key = await Task.Run(() =>
        {
            Directory.CreateDirectory(DirectoryPath);
            var error = NSFileManager.SetSkipBackupAttribute(DirectoryPath, true);
            if (error != null) throw new IOException("Could not protect the vault directory.");
            var existing = Directory.EnumerateFiles(DirectoryPath, "*.swd").Any();
            return VaultKeychain.Unlock(existing);
        });
        lock (Gate)
        {
            if (generation != _generation)
            {
                CryptographicOperations.ZeroMemory(key);
                throw new InvalidOperationException("The app was locked during authentication.");
            }
            if (_key != null) CryptographicOperations.ZeroMemory(_key);
            _key = key;
        }
        Changed?.Invoke(true);
    }

    public static byte[] GetKey()
    {
        lock (Gate) return _key?.ToArray() ?? throw new InvalidOperationException("The vault is locked.");
    }

    public static void Lock()
    {
        bool wasUnlocked;
        lock (Gate)
        {
            _generation++;
            wasUnlocked = _key != null;
            if (_key != null) CryptographicOperations.ZeroMemory(_key);
            _key = null;
        }
        if (wasUnlocked) Changed?.Invoke(false);
    }
}
