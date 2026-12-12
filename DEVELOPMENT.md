# Development status

## iOS work in progress

- Added an encrypted document store, device-only user-presence Keychain key, lock screen, background locking, photo/file import and in-app PDF rendering. The iOS flows have not been tested end-to-end or on an iPhone; do not use with real documents yet.
- Standalone store checks cover encrypted round trips, renaming, deletion, locked access and altered ciphertext. GitHub Actions built for the iOS simulator and an unsigned arm64 iPhone, launched the simulator app, and verified the lock-screen text.
- A manually dispatched TestFlight workflow is prepared but has not been run. It requires an Apple Developer membership, an App Store Connect app, signing certificate and profile, and an App Store Connect API key configured as GitHub variables/secrets. GitHub's manual dispatch requires the workflow to exist on the default branch. Signing, distribution, lifecycle and physical-device testing remain.

## Current direction: simple Android document vault

- File support added: encrypted import of files up to 25 MB, in-app PDF preview, and explicit sharing to a compatible app for other file types. Existing photos remain compatible. On an Android 15 emulator, the release build imported a two-page PDF and a text file, navigated the PDF pages and handed the text file to the system HTML viewer after the sharing warning. Physical-device testing remains.
- A PDF preview is rendered from an anonymous memory file. Other apps receive a temporary plaintext copy after confirmation and may retain it.


- Android now shows a document library with photo previews, search, direct camera capture and photo import. Documents get an automatic name; opening, renaming, pinch-zooming and confirmed deletion are available.
- Original imported/captured image bytes and preview images are individually encrypted using AES-256-GCM under the unlocked vault key; document names are encrypted. Saving verifies that the encrypted image decrypts to the original bytes before committing the SQLite transaction.
- The existing card records and keys are retained but are no longer shown in the main interface. The app no longer asks for card categories or identifiers.
- On an Android 15 emulator, test photos were captured and imported, opened, renamed, deleted, and retained after restart. Both debug and optimized x64 release builds saved and opened a generated 4.3 MB image; the save verifies the original bytes. The app removes its own temporary picker files in normal completion; other camera apps and interrupted operations may leave copies outside its control.
- The release manifest has camera permission but no internet permission. Debug builds receive internet permission automatically from the .NET tooling for debugging.
- Pending: encrypted backup/restore, file-flow device testing and security testing, iOS secure storage/authentication, and iOS testing on a Mac and iPhone. Do not use the app as the sole copy of a real document.

## Completed: Phase 1

- Replaced the stock MAUI landing page with a responsive Vault dashboard.
- Added Vault, Security, and Settings tab navigation.
- Added CommunityToolkit.Mvvm, dependency injection, an in-memory service, and masked dummy cards.
- Added a premium light/dark resource palette and reusable styles.
- Added dashboard search and category filtering.
- Removed Android internet and network-state permissions from the source manifest; .NET still adds internet permission automatically to debug builds.

## Completed: Phase 2

- Added in-memory add, masked details, edit, and confirmed delete flows for the four prototype categories.
- Changes last only until the process exits; the editor requests dummy data and accepts at most four identifier characters.
- Android build succeeded with zero warnings and errors. Device UI testing remains for review.

## Pending

- Cross-platform security: implement iOS Keychain user-presence protection, encrypted persistence, and application locking; independently review and test the Android authentication-bound implementation on physical devices and additional Android versions.
- Android 11 (API 30) or newer is required. The version-0 to version-2 Android migration and key-protection design is documented in `SECURITY-DESIGN.md`.
- iOS currently uses the in-memory dummy service and has no authentication gate or encrypted persistence. Do not use it with real data. The Face ID usage description is configured for the planned iOS authentication flow. An iOS arm64 compilation succeeded on Windows, but deploying and testing on an iPhone requires a Mac/Xcode and signing setup; the user currently has Windows and an iPhone only.
- Phase 3 runtime verification: test persistence, edits, deletion, tampered ciphertext, and missing-key handling on an Android device before storing real data.
- Phase 4 runtime verification: test fingerprint, credential fallback, cancel/failure, missing credentials, backgrounding, activity recreation, and dialogs on supported Android versions.
- Phases 5-8: image handling, expanded filtering, encrypted backup, testing, and packaging.

## Architecture decisions

- The existing single MAUI project remains, organized by Models, Views, ViewModels, Services, and Interfaces.
- CommunityToolkit.Mvvm provides observable state and commands.
- `DummyCardVaultService` is the only data source in Phases 1 and 2; it never persists data.
- The Security tab states that security controls are still pending, avoiding a misleading security claim.

## Phase 3 implementation

- Android stores individually AES-256-GCM-encrypted card records in SQLite, with fresh random nonces and the record ID authenticated as associated data. A random data key is wrapped by an authentication-bound Android Keystore key and cleared from the app's managed byte array when locked.
- Android backups are disabled; the minimum Android version is API 30. Keystore keys are device-bound and uninstalling the app loses the key and vault. No backup/restore is implemented yet.
- Empty new vaults start empty. Phase 2 dummy entries were memory-only and cannot be migrated.
- Initial implementation had no device testing; see the emulator review below. Use dummy data only until security verification is complete.

## Phase 4 implementation

- AndroidX Biometric provides biometric authentication and device-credential fallback. A secure device credential is required; cancellation or an unavailable authenticator leaves the vault locked.
- Android defers card loading until the UI session is unlocked, rejects vault operations while locked, and clears the dashboard card collection when the activity stops. Clearing references and the session key does not guarantee that all managed-memory copies are erased.
- The activity covers the app when stopped, requires authentication when reopened, and sets FLAG_SECURE to prevent screenshots and recent-app previews.
- The new wrapping key is bound to a biometric or device-credential operation via BiometricPrompt CryptoObject. The old unrestricted alias is intentionally retained for recovery of legacy data; legacy copies remain protected by that old key. Do not use real data until independent security verification and a legacy-key retirement strategy are complete.

## Android emulator review

- Android 15 (API 35) x86_64 emulator: app launched, accepted the emulator's device PIN, and displayed the empty vault.
- A dummy Aadhaar card was saved, remained available after force-stop and restart, and its test title was not found as plaintext in the SQLite database or rollback journal.
- The system credential prompt appeared again after both force-stop/restart and a Home/background/return cycle.
- A simulated fingerprint successfully unlocked the app, and the prompt offered PIN fallback. An incorrect PIN did not unlock it.
- Following the dashboard session changes, Android 15 emulator testing confirmed the existing dummy card loads after fingerprint unlock and reloads after backgrounding and unlocking again. The Android build passed with zero warnings and errors.
- Fixed the reported card-details exposure by placing the lock in a separate full-screen window above app dialogs. On Android 15, opening details, backgrounding, returning and canceling biometric authentication left the lock visible; fingerprint retry and PIN fallback both unlocked successfully. Other lifecycle and Android-version combinations remain unverified.
- Replacing a dummy record's ciphertext caused a "Vault unavailable" error. Restoring the test database backup restored the original dummy card.
- Version-0 dummy vault migration on the Android 15 emulator: cancellation left the original record and version unchanged; fingerprint migrated it to version 2; PIN and fingerprint unlocked it afterward, including after process restart. Adding and deleting another dummy card worked.
- A two-record test with one invalid legacy record left both original ciphertexts unchanged, retained version 0 and committed no wrapped key. An altered version-2 ciphertext was rejected. Test databases were restored after each test; the original legacy key and backup copies were retained.
- Android 11–14, physical devices, missing or invalidated Keystore keys, interrupted-process migration, multi-record successful migrations, activity recreation and other lifecycle cases remain unverified.
