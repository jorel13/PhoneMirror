# PhoneMirror

A Windows tray app that lets you see and control your Android phone from your PC, over home Wi-Fi or a USB cable, and copy files from the phone. No account and no cloud service. It uses [scrcpy](https://github.com/Genymobile/scrcpy) for the mirroring.

## Install and use

Run `PhoneMirror-Setup-<version>.exe`. It installs for your Windows account only, needs no administrator rights, and downloads scrcpy during setup. A wizard then helps you add your phone.

Everything else is in the [user guide](Docs/UserGuide.html): adding a phone, copying files, USB, problems, safety and uninstalling. The tray menu opens the same guide.

You need Windows 11 and an Android phone (Android 11 or newer for Wi-Fi). Windows 10 (2004 or newer) is allowed but not tested. The installer is not signed, so Windows may show a warning.

## Build

You need the .NET SDK (10 or newer) and Inno Setup 6.7 (`winget install --id JRSoftware.InnoSetup --exact`).

```powershell
.\installer\build.ps1
```

This writes the app to `dist\PhoneMirror-<version>` and the installer to `dist\PhoneMirror-Setup-<version>.exe`. The version comes from `Directory.Build.props`.

When you run the app from `dist` without installing it, it uses a winget copy of scrcpy (`winget install --id Genymobile.scrcpy --exact`).

Run the tests with `dotnet test`. Set `PHONEMIRROR_REAL_PHONE=1` to include the check that needs a paired phone.

To update scrcpy, change the version, SHA-256 and unpacked size in `installer\PhoneMirror.iss`, then test an install over the previous version.

## Extra tools

- `.\spike\Test-Connection.ps1 Status` shows what adb can see.
- `.\spike\Test-Connection.ps1 Pair` pairs with a 6-digit code: on the phone, tap **Pair device with pairing code** and leave it open.
- Settings are stored in `%APPDATA%\PhoneMirror\settings.json`.

## License

MIT for this code. For third-party parts, see [Docs/Licensing.md](Docs/Licensing.md).
