using Android.Security.Keystore;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;

namespace SecureWallet.Platforms.Android;

internal sealed class AuthenticatedKeyProtector
{
    private const string Alias = "securewallet.vault.wrap.v2";
    private readonly IKey _key;

    public AuthenticatedKeyProtector(bool wrappedKeyExists)
    {
        var store = KeyStore.GetInstance("AndroidKeyStore")!;
        store.Load(null);
        if (!store.ContainsAlias(Alias))
        {
            if (wrappedKeyExists)
                throw new InvalidOperationException("The vault key is unavailable; existing data was preserved.");

            using var generator = KeyGenerator.GetInstance(KeyProperties.KeyAlgorithmAes, "AndroidKeyStore")!;
            using var spec = new KeyGenParameterSpec.Builder(Alias, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)!
                .SetBlockModes(KeyProperties.BlockModeGcm)!
                .SetEncryptionPaddings(KeyProperties.EncryptionPaddingNone)!
                .SetKeySize(256)!
                .SetUserAuthenticationRequired(true)!
                .SetUserAuthenticationParameters(0, (int)(KeyPropertiesAuthType.BiometricStrong | KeyPropertiesAuthType.DeviceCredential))!
                .Build();
            generator.Init(spec);
            generator.GenerateKey();
        }
        _key = store.GetKey(Alias, null) ?? throw new InvalidOperationException("The vault key is unavailable.");
    }

    public Cipher PrepareWrap()
    {
        var cipher = Cipher.GetInstance("AES/GCM/NoPadding")!;
        cipher.Init(CipherMode.EncryptMode, _key);
        return cipher;
    }

    public Cipher PrepareUnwrap(byte[] nonce)
    {
        var cipher = Cipher.GetInstance("AES/GCM/NoPadding")!;
        using var parameters = new GCMParameterSpec(128, nonce);
        cipher.Init(CipherMode.DecryptMode, _key, parameters);
        return cipher;
    }
}
