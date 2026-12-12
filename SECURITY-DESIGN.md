# Security design notes

SecureWallet is a prototype and has not had an independent security review. These notes describe the implementation, not a guarantee of security. Use test documents and keep separate copies of originals.

## Android

Document content and names are encrypted using AES-256-GCM and stored in SQLite. A randomly generated vault data key is protected by an Android Keystore key bound to authentication. AndroidX BiometricPrompt supports strong biometrics or device credentials. The app locks when backgrounded and uses `FLAG_SECURE` to limit screenshots and recent-app previews.

The app retains migration logic for earlier card records. The legacy Keystore key remains for recovery of legacy data. Migration and key handling need additional independent review and failure-path testing. The minimum Android version is 11 (API 30).

## iOS

Documents and their metadata are encrypted as individual files using AES-256-GCM. A device-only Keychain item protects the encryption key with user presence. The vault locks and the app is covered when inactive. The vault directory is excluded from backup. Removing the device passcode can delete the Keychain key and make documents inaccessible.

The iOS build and lock-screen startup have been checked in a simulator, but authentication, persistence, file handling and lifecycle behavior have not yet been validated end to end on a physical device.

## Shared limitations

- No backup or restore exists. Device loss, app removal or key loss can permanently remove access.
- The system camera, file picker and external apps can create or keep plaintext copies outside the vault. External apps can retain or transmit shared files.
- Clearing session keys and references does not guarantee that managed-memory copies have been erased.
- Device and OS-version coverage, tampering and recovery scenarios, and an independent security review remain outstanding.
