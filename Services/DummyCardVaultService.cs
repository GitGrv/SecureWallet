using SecureWallet.Interfaces;
using SecureWallet.Models;
namespace SecureWallet.Services;
public sealed class DummyCardVaultService : ICardVaultService
{
    private readonly List<VaultCard> _cards = [new() { Title = "Aarav Sharma", Category = CardCategory.Aadhaar, MaskedIdentifier = "•••• •••• 4831", AccentHex = "#2563EB" }, new() { Title = "Personal PAN", Category = CardCategory.Pan, MaskedIdentifier = "ABCP••••9K", AccentHex = "#7C3AED" }, new() { Title = "HDFC Platinum", Category = CardCategory.CreditCard, MaskedIdentifier = "•••• 4242", AccentHex = "#0F766E" }, new() { Title = "Driving Licence", Category = CardCategory.DrivingLicence, MaskedIdentifier = "DL-••••-1028", AccentHex = "#C2410C" }];
    public Task<IReadOnlyList<VaultCard>> GetCardsAsync() => Task.FromResult<IReadOnlyList<VaultCard>>(_cards.ToArray());
    public void Save(VaultCard card, VaultCard? original = null) { if (original != null) { var index = _cards.IndexOf(original); if (index >= 0) { _cards[index] = card; return; } } _cards.Add(card); }
    public void Delete(VaultCard card) => _cards.Remove(card);
}
