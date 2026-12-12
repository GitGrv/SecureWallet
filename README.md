# SecureWallet

An offline personal document vault for Android. Take a photo or import a file, then open it later from the document library. Original file bytes are encrypted in SQLite; document names and photo previews are encrypted too. A device-bound Android Keystore key protects the data key, and the app requests biometric or device-credential authentication.

## Prerequisites

- .NET 10 SDK with the .NET MAUI Android workload
- Android SDK/emulator or a USB-connected Android device running Android 11 (API 30) or later

## Run

```powershell
dotnet build -f net10.0-android
dotnet build -t:Run -f net10.0-android
```

## Current limitations

- Android accepts files up to 25 MB. Images and PDFs can be viewed inside the app; other file types require a compatible installed app. Imported files use their original name, which can be changed later. Password-protected or malformed PDFs may not open.
- Opening another file type shares a temporary unencrypted copy with the app selected. That app can retain or transmit it. The temporary copy is removed when SecureWallet returns or at the next start after interruption.
- **There is no backup or restore yet.** Android backup is disabled. Uninstalling the app or losing/resetting the device can permanently remove the saved images and their device-bound key. Keep your physical originals and another copy; do not use this prototype as the only copy.
- On iOS, the vault key requires a device passcode and stays on the device. Removing the passcode deletes the key and can make saved files permanently inaccessible. iOS vault data is excluded from backups, and cannot be transferred to another device.
- The system camera or file picker can create temporary plaintext copies outside the vault. The app tries to remove its own picker-cache copy after processing, but cannot control copies saved by other apps or cleanup after interruption.
- The Android 15 emulator has been used for initial testing, but physical-device testing and a full security review are still needed. Use test files until then.
- iOS storage, authentication and file handling are in development and have not yet been validated on a simulator or device. Do not use the iOS build with real documents. An Apple-hosted build and signing are required for iPhone installation.
- The Android release manifest does not request internet access. The .NET Android toolchain automatically adds internet permission to debug builds for the debugger.
