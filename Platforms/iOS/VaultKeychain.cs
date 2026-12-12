using Foundation;
using LocalAuthentication;
using Security;
using System.Security.Cryptography;

namespace SecureWallet.Platforms.iOS;

// Device-only key protected by Face ID/Touch ID or the device passcode.
// The caller must clear the returned bytes when the app locks.
internal static class VaultKeychain
{
    private const string Service = "com.securewallet.document-vault";
    private const string Account = "vault-key-v1";

    public static byte[] Unlock(bool encryptedDocumentsExist)
    {
        using var context = new LAContext { LocalizedReason = "Unlock your documents" };
        using var query = new SecRecord(SecKind.GenericPassword)
        {
            Service = Service,
            Account = Account,
            AuthenticationContext = context
        };
        using var result = SecKeyChain.QueryAsRecord(query, out var status);
        if (status == SecStatusCode.Success)
        {
            var key = result?.ValueData?.ToArray() ?? throw new CryptographicException("Vault key is unavailable.");
            if (key.Length == 32) return key;
            CryptographicOperations.ZeroMemory(key);
            throw new CryptographicException("Invalid vault key.");
        }
        if (status != SecStatusCode.ItemNotFound) throw new CryptographicException($"Vault authentication failed ({status}).");
        if (encryptedDocumentsExist) throw new CryptographicException("Vault key is missing; existing documents have been preserved.");

        var generated = RandomNumberGenerator.GetBytes(32);
        try
        {
            using var access = new SecAccessControl(SecAccessible.WhenPasscodeSetThisDeviceOnly, SecAccessControlCreateFlags.UserPresence);
            using var value = NSData.FromArray(generated);
            using var record = new SecRecord(SecKind.GenericPassword)
            {
                Service = Service,
                Account = Account,
                AccessControl = access,
                ValueData = value
            };
            var added = SecKeyChain.Add(record);
            if (added != SecStatusCode.Success && added != SecStatusCode.DuplicateItem)
                throw new CryptographicException($"Could not protect the vault key ({added}).");
        }
        finally { CryptographicOperations.ZeroMemory(generated); }

        // Always retrieve the key through the access-controlled Keychain item.
        return Unlock(encryptedDocumentsExist: true);
    }
}
