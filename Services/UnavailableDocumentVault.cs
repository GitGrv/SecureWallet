using SecureWallet.Interfaces;
using SecureWallet.Models;

namespace SecureWallet.Services;

// Never silently fall back to storing real documents without encryption.
public sealed class UnavailableDocumentVault : IDocumentVault
{
    private static NotSupportedException Unavailable() => new("Secure document storage is not available on this platform yet.");
    public Task<IReadOnlyList<VaultDocument>> GetDocumentsAsync() => Task.FromException<IReadOnlyList<VaultDocument>>(Unavailable());
    public Task SaveAsync(VaultDocument document, byte[] image) => Task.FromException(Unavailable());
    public Task<byte[]> GetImageAsync(string id) => Task.FromException<byte[]>(Unavailable());
    public Task RenameAsync(VaultDocument document, string name) => Task.FromException(Unavailable());
    public Task DeleteAsync(string id) => Task.FromException(Unavailable());
}
