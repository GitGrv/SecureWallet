# Authentication-bound vault: implementation plan

Status: the Android version-2 implementation and legacy migration are connected and have initial Android 15 emulator coverage. Further device and failure-path verification is pending. The iOS target currently uses dummy in-memory data and does not implement vault security.

## Android

The minimum is Android 11 (API 30). A versioned Android Keystore key requires authentication for each key-wrapping or unwrapping operation. AndroidX BiometricPrompt uses a `CryptoObject` and permits strong biometrics or device credentials. A randomly generated data-encryption key is wrapped by this Keystore key; card records use AES-256-GCM under the data key. The session data-key byte array and dashboard card references are cleared when the app locks; managed-runtime copies cannot be guaranteed erased.

The legacy version-0 database is encrypted under a different, unrestricted Keystore key. Migration authenticates first, decrypts and validates the legacy records, and writes the re-encrypted records, wrapped key and version marker in one SQLite transaction. The legacy Keystore key is retained; do not remove it without a separately verified recovery and retirement plan. A missing key for existing wrapped-key metadata is not regenerated. Authentication, migration and integrity failures do not reset the database.

Use fresh nonces and authenticated record identifiers; reject invalid tags and unknown database versions. Do not log plaintext or keys. Verify interrupted migration, missing or invalidated keys, biometric and credential authentication, cancellation, backgrounding, reauthentication, data preservation, and failure paths on Android devices and emulators.

## iOS

Use a separate iOS implementation with a non-synchronizing, device-only Keychain item protected by user presence for the data-encryption key, with Face ID or device-passcode fallback. Use AES-256-GCM for encrypted SQLite records and exclude the database from backup until encrypted export is implemented. Clear decrypted state when locking and cover the application when it becomes inactive. The existing iOS dummy data is memory-only; there is no iOS vault to migrate.

iOS device signing, deployment, and real-device security validation require access to a Mac with compatible Xcode. Managed iOS compilation on Windows does not verify Keychain, Face ID, device lifecycle, or deployment.
