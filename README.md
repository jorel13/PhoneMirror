# PhoneMirror

A Windows tray app that lets you see and control your Android phone from your PC over home Wi-Fi. No account and no cloud service. It uses [scrcpy](https://github.com/Genymobile/scrcpy) for the mirroring.

Early development: there is no installer yet.

## Set up

You need Windows 11, an Android 11 or newer phone on the same network, and scrcpy (`winget install --id Genymobile.scrcpy --exact`).

1. Build with the .NET SDK (10 or newer) and start the app:

   ```powershell
   dotnet publish src\PhoneMirror.App -c Release --no-self-contained -o dist\PhoneMirror
   .\dist\PhoneMirror\PhoneMirror.exe
   ```

2. The setup wizard opens if no phone is connected or remembered. To open it later, right-click the tray icon and choose **Add a phone**.
3. Follow the steps and scan the QR code from the phone's **Wireless debugging** page (not the camera app). Each code works for one attempt.

On Samsung phones, the wizard asks you to turn off Auto Blocker because it can block debugging. That also removes its other protections, so only install apps from places you trust.

## Use

- **Double-click** the tray icon to connect to the last phone you used.
- **Right-click** for phones, Connect or Disconnect, Add a phone, Settings and Exit.
- **Settings** covers the phone's screen, sound, starting with Windows, and forgetting a phone. Forgetting only removes it from the app's list. To remove this PC's access, use Paired devices on the phone.
- Settings are stored in `%APPDATA%\PhoneMirror\settings.json`.

Run the tests with `dotnet test`. Set `PHONEMIRROR_REAL_PHONE=1` to include the check that needs a paired phone.

## Troubleshooting

- **Phone not found:** turn Wireless debugging off and on again.
- **QR code does not work:** pair with a 6-digit code instead. On the phone, tap **Pair device with pairing code**, leave it open, and run `.\spike\Test-Connection.ps1 Pair`.
- `.\spike\Test-Connection.ps1 Status` shows what adb can see.

## License

MIT for this code. For third-party parts, see [Docs/Licensing.md](Docs/Licensing.md).
