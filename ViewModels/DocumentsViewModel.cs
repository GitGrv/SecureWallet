using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using SecureWallet.Interfaces;
using SecureWallet.Models;

namespace SecureWallet.ViewModels;

public partial class DocumentsViewModel(IDocumentVault vault) : ObservableObject
{
    private IReadOnlyList<VaultDocument> _all = [];
    private int _generation;
    public ObservableCollection<VaultDocument> Documents { get; } = [];
    [ObservableProperty] private string searchText = string.Empty;

    public async Task ReloadAsync()
    {
        var generation = _generation;
        var documents = await vault.GetDocumentsAsync();
        if (generation != _generation) { foreach (var document in documents) document.ClearThumbnail(); return; }
        foreach (var document in _all) document.ClearThumbnail();
        _all = documents;
        ApplyFilter();
    }

    public void Clear()
    {
        _generation++;
        foreach (var document in _all) document.ClearThumbnail();
        _all = [];
        Documents.Clear();
    }

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    private void ApplyFilter()
    {
        Documents.Clear();
        foreach (var document in _all.Where(d => string.IsNullOrWhiteSpace(SearchText) || d.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase)))
            Documents.Add(document);
    }
}
