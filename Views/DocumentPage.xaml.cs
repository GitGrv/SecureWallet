using System.Security.Cryptography;
using SecureWallet.Interfaces;
using SecureWallet.Models;
#if ANDROID
using VaultSession = SecureWallet.Platforms.Android.VaultSession;
#elif IOS
using VaultSession = SecureWallet.Platforms.iOS.IosVaultSession;
#endif

namespace SecureWallet.Views;

public partial class DocumentPage : ContentPage
{
    private readonly VaultDocument _document;
    private readonly IDocumentVault _vault;
    private byte[]? _imageBytes;
    private byte[]? _pdfPreview;
    private int _generation;
    private double _startingScale = 1;
    private bool _visible;
    private int _pdfPage;
    private int _pdfPageCount;

    public DocumentPage(VaultDocument document, IDocumentVault vault)
    {
        InitializeComponent();
        _document = document;
        _vault = vault;
        DocumentName.Text = document.Name;
        DocumentDate.Text = document.DateLabel;
#if ANDROID || IOS
        Loaded += (_, _) => VaultSession.Changed += OnSessionChanged;
        Unloaded += (_, _) => VaultSession.Changed -= OnSessionChanged;
#endif
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _visible = true;
#if ANDROID || IOS
        if (!VaultSession.IsUnlocked) return;
#endif
        await LoadImageAsync();
    }

    protected override void OnDisappearing()
    {
        _visible = false;
        ClearImage();
        base.OnDisappearing();
    }

#if ANDROID || IOS
    private async void OnSessionChanged(bool unlocked)
    {
        if (!unlocked) { ClearImage(); return; }
        if (_visible) await LoadImageAsync();
    }
#endif

    private async Task LoadImageAsync()
    {
        var generation = _generation;
        try
        {
            var bytes = await _vault.GetImageAsync(_document.Id);
            if (!_visible || generation != _generation) { CryptographicOperations.ZeroMemory(bytes); return; }
            ClearImage();
            _imageBytes = bytes;
            FileActions.IsVisible = !_document.IsImage && !_document.IsPdf;
            PdfControls.IsVisible = _document.IsPdf;
            if (_document.IsImage)
                Photo.Source = ImageSource.FromStream(() => new MemoryStream(bytes, writable: false));
#if ANDROID || IOS
            else if (_document.IsPdf)
                RenderPdfPage();
#endif
        }
        catch (Exception) { await DisplayAlertAsync("Couldn't open document", "The file couldn't be opened. Your saved data hasn't been reset.", "OK"); }
    }

    private void ClearImage()
    {
        _generation++;
        Photo.Source = null;
        Photo.Scale = 1;
        if (_pdfPreview != null) CryptographicOperations.ZeroMemory(_pdfPreview);
        _pdfPreview = null;
        if (_imageBytes != null) CryptographicOperations.ZeroMemory(_imageBytes);
        _imageBytes = null;
    }

#if ANDROID || IOS
    private void RenderPdfPage()
    {
        if (_imageBytes == null) return;
#if ANDROID
        var rendered = SecureWallet.Platforms.Android.PdfPreview.Render(_imageBytes, _pdfPage);
#else
        var rendered = SecureWallet.Platforms.iOS.PdfPreview.Render(_imageBytes, _pdfPage);
#endif
        Photo.Source = null;
        if (_pdfPreview != null) CryptographicOperations.ZeroMemory(_pdfPreview);
        _pdfPreview = rendered.Image;
        _pdfPageCount = rendered.PageCount;
        Photo.Source = ImageSource.FromStream(() => new MemoryStream(rendered.Image, writable: false));
        PageNumber.Text = $"{_pdfPage + 1} / {_pdfPageCount}";
    }
#endif
    private void OnPreviousPageClicked(object? sender, EventArgs e)
    {
#if ANDROID || IOS
        if (_pdfPage > 0) { _pdfPage--; RenderPdfPage(); }
#endif
    }
    private void OnNextPageClicked(object? sender, EventArgs e)
    {
#if ANDROID || IOS
        if (_pdfPage + 1 < _pdfPageCount) { _pdfPage++; RenderPdfPage(); }
#endif
    }
    private async void OnOpenFileClicked(object? sender, EventArgs e)
    {
#if ANDROID
        if (_imageBytes == null) return;
        if (!await DisplayAlertAsync("Open in another app?", "A temporary copy will be shared with the app you choose. That app may keep a copy or connect to the internet.", "Continue", "Cancel")) return;
        try { SecureWallet.Platforms.Android.ExternalDocument.Open(_imageBytes, _document.ContentType, _document.OriginalFileName); }
        catch (Exception) { await DisplayAlertAsync("Couldn't open file", "Install an app that can open this file type and try again.", "OK"); }
#elif IOS
        if (_imageBytes == null) return;
        if (!await DisplayAlertAsync("Open in another app?", "A temporary copy will be shared with the app you choose. That app may keep a copy or connect to the internet.", "Continue", "Cancel")) return;
        try { await SecureWallet.Platforms.iOS.ExternalDocument.OpenAsync(_imageBytes, _document.OriginalFileName); }
        catch (Exception) { await DisplayAlertAsync("Couldn't open file", "No compatible app could open this file.", "OK"); }
#endif
    }

    private void OnPinchUpdated(object? sender, PinchGestureUpdatedEventArgs e)
    {
        if (e.Status == GestureStatus.Started) _startingScale = Photo.Scale;
        else if (e.Status == GestureStatus.Running) Photo.Scale = Math.Clamp(_startingScale * e.Scale, 1, 4);
    }

    private async void OnBackClicked(object? sender, EventArgs e) => await Navigation.PopAsync();

    private async void OnRenameClicked(object? sender, EventArgs e)
    {
        var name = await DisplayPromptAsync("Rename document", "Choose a name", initialValue: _document.Name, maxLength: 100);
        if (name == null || string.IsNullOrWhiteSpace(name)) return;
        try { await _vault.RenameAsync(_document, name.Trim()); DocumentName.Text = _document.Name; }
        catch (Exception) { await DisplayAlertAsync("Couldn't rename", "Your document hasn't been changed.", "OK"); }
    }

    private async void OnDeleteClicked(object? sender, EventArgs e)
    {
        if (!await DisplayAlertAsync("Delete document?", "This removes the saved file from your vault.", "Delete", "Cancel")) return;
        try { await _vault.DeleteAsync(_document.Id); await Navigation.PopAsync(); }
        catch (Exception) { await DisplayAlertAsync("Couldn't delete", "Your document hasn't been removed.", "OK"); }
    }
}
