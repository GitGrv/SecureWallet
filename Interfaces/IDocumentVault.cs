using SecureWallet.Models;

namespace SecureWallet.Interfaces;

public interface IDocumentVault
{
    Task<IReadOnlyList<VaultDocument>> GetDocumentsAsync();
    Task SaveAsync(VaultDocument document, byte[] image);
    Task<byte[]> GetImageAsync(string id);
    Task RenameAsync(VaultDocument document, string name);
    Task DeleteAsync(string id);
}
