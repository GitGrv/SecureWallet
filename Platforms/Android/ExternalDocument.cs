using Android.App;
using Android.Content;
using FileProvider = AndroidX.Core.Content.FileProvider;

namespace SecureWallet.Platforms.Android;

[ContentProvider(new[] { "com.companyname.securewallet.vaultviewer" }, Exported = false, GrantUriPermissions = true)]
[MetaData("android.support.FILE_PROVIDER_PATHS", Resource = "@xml/vault_viewer_paths")]
public sealed class VaultViewerProvider : FileProvider { }

internal static class ExternalDocument
{
    private static string DirectoryPath => Path.Combine(FileSystem.CacheDirectory, "vault-external-view");
    private static string? _activePath;
    private static bool _backgrounded;

    public static void Open(byte[] bytes, string contentType, string originalName)
    {
        CleanupActive();
        Directory.CreateDirectory(DirectoryPath);
        var extension = Path.GetExtension(originalName).ToLowerInvariant();
        if (extension.Length > 12 || extension.Any(c => c != '.' && !char.IsAsciiLetterOrDigit(c))) extension = "";
        var path = Path.Combine(DirectoryPath, Guid.NewGuid().ToString("N") + extension);
        try
        {
            File.WriteAllBytes(path, bytes);
            var activity = Platform.CurrentActivity ?? throw new InvalidOperationException("No active window.");
            using var file = new Java.IO.File(path);
            var uri = FileProvider.GetUriForFile(activity, activity.PackageName + ".vaultviewer", file)!;
            using var intent = new Intent(Intent.ActionView);
            intent.SetDataAndType(uri, contentType);
            intent.AddFlags(ActivityFlags.GrantReadUriPermission);
            _activePath = path;
            _backgrounded = false;
            activity.StartActivity(Intent.CreateChooser(intent, "Open file"));
        }
        catch { if (File.Exists(path)) File.Delete(path); _activePath = null; throw; }
    }

    public static void Backgrounded() { if (_activePath != null) _backgrounded = true; }
    public static void Resumed() { if (_backgrounded) CleanupActive(); }
    public static void CleanupActive()
    {
        if (_activePath != null && File.Exists(_activePath)) File.Delete(_activePath);
        _activePath = null;
        _backgrounded = false;
    }

    public static void CleanupStale()
    {
        if (!Directory.Exists(DirectoryPath)) return;
        foreach (var path in Directory.EnumerateFiles(DirectoryPath))
            if (Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out _)) File.Delete(path);
    }
}
