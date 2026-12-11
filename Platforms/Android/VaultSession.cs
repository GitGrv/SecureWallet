namespace SecureWallet.Platforms.Android;

// UI-level session only. The legacy Keystore key is not authentication-bound.
public static class VaultSession
{
    public static bool IsUnlocked { get; private set; }
    public static event Action<bool>? Changed;

    public static void SetUnlocked(bool unlocked)
    {
        if (IsUnlocked == unlocked) return;
        IsUnlocked = unlocked;
        Changed?.Invoke(unlocked);
    }

    public static void RequireUnlocked()
    {
        if (!IsUnlocked) throw new InvalidOperationException("The vault is locked.");
    }
}
