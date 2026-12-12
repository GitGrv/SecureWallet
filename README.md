# SecureWallet

**Your important documents, available offline.**

SecureWallet is a personal document vault built with .NET MAUI. Take a photo or import a file, then find and open it from a simple library on your device. The project focuses on local storage and device authentication.

> **Prototype:** The app has not had an independent security review. Android has initial emulator coverage; iOS has compiled and reached its lock screen in a simulator, but has not been tested end to end or on a physical iPhone. Use test documents while evaluating it.

## What it does

- Capture document photos or import files up to 25 MB.
- Browse, search, open, rename and delete saved documents.
- View images and PDFs in the app; open other file types with a compatible app.
- Encrypt saved document content and names, and require device authentication to unlock the vault.
- Lock the vault when the app is backgrounded.

## Platform status

| Platform | Status |
| --- | --- |
| Android 11+ | Document flows and authentication have initial Android 15 emulator coverage. Physical-device and broader security testing remain. |
| iOS 15+ | Encrypted storage and authentication are implemented. Simulator startup and unsigned device compilation passed; installation and end-to-end testing on an iPhone remain. |
| Windows and Mac Catalyst | Project targets exist, but secure document storage is not implemented for these platforms. |

## How storage and privacy work

On Android, encrypted document data is stored in SQLite. AES-256-GCM protects the content and metadata; an authentication-bound Android Keystore key protects the vault key. On iOS, encrypted document files use AES-256-GCM, and a device-only Keychain item protects the key with user presence. The apps use platform authentication with device-credential fallback.

The Android release manifest does not request internet access. Debug builds can receive internet permission from the .NET tooling for debugging. See [Security design](SECURITY-DESIGN.md) for implementation notes and limitations.

**There is no backup or restore yet.** Uninstalling the app, losing or resetting the device, or losing access to a device-bound key can permanently remove access to the vault. On iOS, removing the device passcode deletes the protected key. Keep original documents and separate copies; do not rely on this prototype as your only copy.

The camera, system file picker and external apps can create or retain plaintext copies outside the vault. When a file is opened in another app, that app can retain or transmit its copy.

## Getting started

### Android

Install the .NET 10 SDK, the .NET MAUI Android workload, and the Android SDK. Use an Android 11+ device or emulator.

```powershell
dotnet workload install maui-android
dotnet build SecureWallet.csproj -f net10.0-android
dotnet build SecureWallet.csproj -t:Run -f net10.0-android
```

In Visual Studio, select the Android target and a connected device or emulator before running. The Windows target does not provide the Android vault.

### iOS

Native iOS builds require the .NET MAUI iOS workload and a compatible Apple build environment. Installing on an iPhone also requires signing and device provisioning. The [iOS build workflow](.github/workflows/ios-compile.yml) builds a simulator app and produces an unsigned iPhone artifact for testing; an unsigned artifact cannot be installed directly.

## Checks

Run the platform-neutral encrypted storage checks with the .NET 10 SDK:

```powershell
dotnet run --project tests/EncryptedDocumentStore.Checks/EncryptedDocumentStore.Checks.csproj
```

The iOS workflow also checks simulator startup and compiles an unsigned device build. These checks do not replace physical-device, lifecycle or independent security testing.

## Project layout

- `Views/` and `ViewModels/` — document library and app interface.
- `Platforms/Android/` — Android vault, authentication and file viewing.
- `Platforms/iOS/` — iOS authentication, key protection and platform integrations.
- `Services/EncryptedDocumentStore.cs` — encrypted document-file storage used on iOS.
- `tests/` — encrypted-store checks and iOS startup check.

See [Development status](DEVELOPMENT.md) for test coverage and outstanding work.
