# Development status

SecureWallet is an offline document-vault prototype for Android and iOS. It is not ready to be the sole copy of a document or to be relied on for sensitive data.

## Implemented

- Capture photos, import files up to 25 MB, search the library, rename and delete documents, and preview images and PDFs.
- Android: encrypted SQLite storage, an authentication-bound Keystore key, biometric or device-credential unlock, and background locking.
- iOS: encrypted document files, a device-only Keychain key protected by user presence, background locking and a privacy cover.
- Standalone encrypted-store checks cover round trips, renaming, deletion, locked access and altered ciphertext.

## Validation so far

- Android 15 emulator: photo capture and import, opening, renaming, deletion, persistence, PDF preview, external file handoff and initial authentication and lock flows.
- GitHub Actions: iOS simulator and unsigned arm64 device compilation, simulator launch and lock-screen text check.

These checks are not a security audit. Android device coverage and iOS end-to-end and physical-device coverage are still needed.

## Remaining work

- Test Android on physical phones and tablets, including file import, authentication, lifecycle and failure paths.
- Sign, install and test iOS on a physical iPhone, including Face ID or passcode, file and photo import, persistence, locking and failure paths.
- Design and verify encrypted backup and restore. Currently the vault is device-bound and can be lost on uninstall, device reset or key loss.
- Independently review the security design, including Android legacy migration, key invalidation, plaintext handoffs and memory handling.
- Complete release signing, distribution and broader device/version testing.

Windows and Mac Catalyst targets do not implement secure document storage. The repository retains earlier card-vault code and migration logic; the current user-facing workflow is a document library.
