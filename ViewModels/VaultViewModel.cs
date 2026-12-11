using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SecureWallet.Interfaces;
using SecureWallet.Models;
namespace SecureWallet.ViewModels;
public partial class VaultViewModel(ICardVaultService cardVaultService) : ObservableObject
{
    private IReadOnlyList<VaultCard> _allCards = [];
    private int _generation;
    public ObservableCollection<VaultCard> Cards { get; } = [];
    public IReadOnlyList<string> Categories { get; } = ["All cards", "Aadhaar", "PAN", "Credit Card", "Driving Licence"];
    [ObservableProperty] private string searchText = string.Empty;
    [ObservableProperty] private string selectedCategory = "All cards";
    public int CardCount => _allCards.Count;
    public void Save(VaultCard card, VaultCard? original = null) => cardVaultService.Save(card, original);
    public void Delete(VaultCard card) => cardVaultService.Delete(card);
    public void Clear() { _generation++; _allCards = []; Cards.Clear(); OnPropertyChanged(nameof(CardCount)); }
    [RelayCommand] private async Task LoadAsync()
    {
        var generation = _generation;
        var cards = await cardVaultService.GetCardsAsync();
        if (generation != _generation) return;
        _allCards = cards;
        ApplyFilters();
    }
    partial void OnSearchTextChanged(string value) => ApplyFilters();
    partial void OnSelectedCategoryChanged(string value) => ApplyFilters();
    private void ApplyFilters()
    {
        var result = _allCards.Where(c => (SelectedCategory == "All cards" || c.CategoryLabel.Equals(SelectedCategory.ToUpperInvariant(), StringComparison.OrdinalIgnoreCase)) && (string.IsNullOrWhiteSpace(SearchText) || c.Title.Contains(SearchText, StringComparison.OrdinalIgnoreCase) || c.CategoryLabel.Contains(SearchText, StringComparison.OrdinalIgnoreCase)));
        Cards.Clear(); foreach (var card in result) Cards.Add(card); OnPropertyChanged(nameof(CardCount));
    }
}
