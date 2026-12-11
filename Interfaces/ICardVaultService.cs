using SecureWallet.Models;
namespace SecureWallet.Interfaces;
public interface ICardVaultService { Task<IReadOnlyList<VaultCard>> GetCardsAsync(); void Save(VaultCard card, VaultCard? original = null); void Delete(VaultCard card); }
