using System.Security.Cryptography;
using SecureWallet.Interfaces;
using SecureWallet.Models;
using SecureWallet.ViewModels;

namespace SecureWallet.Views;

public partial class VaultPage : ContentPage
{
    private readonly DocumentsViewModel _viewModel;
    private readonly IDocumentVault _vault;
#if ANDROID
    private const int MaxFileBytes = 25 * 1024 * 1024;
    private bool _picking;
#endif

    public VaultPage(DocumentsViewModel viewModel, IDocumentVault vault)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        _vault = vault;
#if ANDROID
        Loaded += (_, _) => SecureWallet.Platforms.Android.VaultSession.Changed += OnSessionChanged;
        Unloaded += (_, _) => { SecureWallet.Platforms.Android.VaultSession.Changed -= OnSessionChanged; _viewModel.Clear(); };
#else
        PlatformNotice.IsVisible = true;
#endif
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
#if ANDROID
        if (SecureWallet.Platforms.Android.VaultSession.IsUnlocked) await ReloadAsync();
#else
        await Task.CompletedTask;
#endif
    }

#if ANDROID
    private async void OnSessionChanged(bool unlocked)
    {
        if (!unlocked) { _viewModel.Clear(); return; }
        await ReloadAsync();
    }

    private static async Task WaitForUnlockAsync()
    {
        if (SecureWallet.Platforms.Android.VaultSession.IsUnlocked) return;
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Changed(bool unlocked) { if (unlocked) ready.TrySetResult(); }
        SecureWallet.Platforms.Android.VaultSession.Changed += Changed;
        try
        {
            if (SecureWallet.Platforms.Android.VaultSession.IsUnlocked) return;
            await ready.Task;
        }
        finally { SecureWallet.Platforms.Android.VaultSession.Changed -= Changed; }
    }
#endif

    private async Task ReloadAsync()
    {
        try { await _viewModel.ReloadAsync(); }
        catch (Exception) { await DisplayAlertAsync("Couldn't open documents", "Your vault couldn't be opened. Your saved data hasn't been reset.", "OK"); }
    }

    private async void OnCaptureClicked(object? sender, EventArgs e) => await AddFileAsync(true);
    private async void OnImportClicked(object? sender, EventArgs e) => await AddFileAsync(false);

    private async Task AddFileAsync(bool camera)
    {
#if !ANDROID
        await DisplayAlertAsync("Not available yet", "Secure document storage is not available on this platform yet.", "OK");
#else
        if (_picking) return;
        _picking = true;
        byte[]? bytes = null;
        FileResult? file = null;
        try
        {
            if (camera)
            {
                if (!MediaPicker.Default.IsCaptureSupported) { await DisplayAlertAsync("Camera unavailable", "You can import a photo instead.", "OK"); return; }
                file = await MediaPicker.Default.CapturePhotoAsync();
            }
            else
            {
                file = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Choose a file" });
            }
            if (file == null) return;

            await using var input = await file.OpenReadAsync();
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            try
            {
                int read;
                while ((read = await input.ReadAsync(chunk)) != 0)
                {
                    if (buffer.Length + read > MaxFileBytes) throw new InvalidDataException("The file is larger than 25 MB.");
                    await buffer.WriteAsync(chunk.AsMemory(0, read));
                }
                if (buffer.Length == 0) throw new InvalidDataException("The file is empty.");
                bytes = buffer.ToArray();
            }
            finally
            {
                CryptographicOperations.ZeroMemory(chunk);
                if (buffer.TryGetBuffer(out var segment)) CryptographicOperations.ZeroMemory(segment.AsSpan());
            }
            await WaitForUnlockAsync();
            var now = DateTimeOffset.Now;
            var originalName = Path.GetFileName(file.FileName ?? string.Empty);
            var extension = Path.GetExtension(originalName).TrimStart('.').ToLowerInvariant();
            var contentType = camera ? "image/jpeg" : global::Android.Webkit.MimeTypeMap.Singleton?.GetMimeTypeFromExtension(extension) ?? file.ContentType ?? "application/octet-stream";
            var name = camera ? $"Document · {now:dd MMM yyyy, h:mm tt}" : originalName;
            if (string.IsNullOrWhiteSpace(name)) name = $"Document · {now:dd MMM yyyy, h:mm tt}";
            if (name.Length > 100) name = name[..100];
            var document = new VaultDocument { Name = name, CreatedAt = now, ContentType = contentType, OriginalFileName = originalName };
            await _vault.SaveAsync(document, bytes);
            await ReloadAsync();
        }
        catch (PermissionException) { await DisplayAlertAsync("Camera access needed", "Allow camera access, or import an existing photo.", "OK"); }
        catch (InvalidDataException ex) { await DisplayAlertAsync("Couldn't add file", ex.Message, "OK"); }
        catch (Exception) { await DisplayAlertAsync("Couldn't add file", "The file wasn't saved. Please try again.", "OK"); }
        finally
        {
            if (bytes != null) CryptographicOperations.ZeroMemory(bytes);
            if (file != null) DeletePickerCacheCopy(file);
            _picking = false;
        }
#endif
    }

#if ANDROID
    private static void DeletePickerCacheCopy(FileResult file)
    {
        try
        {
            using var cacheDirectory = new Java.IO.File(FileSystem.CacheDirectory);
            using var selectedFile = new Java.IO.File(file.FullPath);
            var cache = cacheDirectory.CanonicalPath!.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var path = selectedFile.CanonicalPath!;
            if (path.StartsWith(cache, StringComparison.Ordinal) && File.Exists(path)) File.Delete(path);
        }
        catch (Exception) { /* A picker result is not necessarily an app-owned filesystem path. */ }
    }
#endif

    private async void OnDocumentSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is CollectionView collection) collection.SelectedItem = null;
        if (e.CurrentSelection.FirstOrDefault() is not VaultDocument document) return;
        await Navigation.PushAsync(new DocumentPage(document, _vault));
    }
}
