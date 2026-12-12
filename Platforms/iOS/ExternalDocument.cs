using System.Security.Cryptography;

namespace SecureWallet.Platforms.iOS;

internal static class ExternalDocument
{
    private static string DirectoryPath => Path.Combine(FileSystem.CacheDirectory, "vault-external-view");

    public static async Task OpenAsync(byte[] bytes, string originalName)
    {
        var copy = bytes.ToArray();
        var extension = Path.GetExtension(originalName).ToLowerInvariant();
        if (extension.Length > 12 || extension.Any(c => c != '.' && !char.IsAsciiLetterOrDigit(c))) extension = "";
        Directory.CreateDirectory(DirectoryPath);
        var path = Path.Combine(DirectoryPath, Guid.NewGuid().ToString("N") + extension);
        try
        {
            await File.WriteAllBytesAsync(path, copy);
            await Share.Default.RequestAsync(new ShareFileRequest { Title = "Open file", File = new ShareFile(path) });
        }
        finally
        {
            CryptographicOperations.ZeroMemory(copy);
            if (File.Exists(path)) File.Delete(path);
        }
    }

    public static void CleanupStale()
    {
        if (!Directory.Exists(DirectoryPath)) return;
        foreach (var path in Directory.EnumerateFiles(DirectoryPath))
            if (Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out _)) File.Delete(path);
    }
}
